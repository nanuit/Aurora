using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Aurora.IO;

namespace AuroraUnitTests;

/// <summary>
/// tests without a real port, received data is put into the queue filled by the port
/// </summary>
public class AuroraSerial
{
    private const int Timeout = 5000;

    private static BlockingCollection<string> ReceiverQueue(Serial serial)
    {
        FieldInfo field = typeof(Serial).GetField("m_ReceiverQueue", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (BlockingCollection<string>)field.GetValue(serial)!;
    }

    [Test]
    public void TestReceiveLines()
    {
        using Serial serial = new Serial();
        using BlockingCollection<string> lines = new BlockingCollection<string>();
        serial.LinesReceived += line => lines.Add(line);

        ReceiverQueue(serial).Add("first\r\nsec");
        ReceiverQueue(serial).Add("ond\r\n");

        Assert.That(lines.TryTake(out string? line, Timeout), Is.True);
        Assert.That(line, Is.EqualTo("first"));
        Assert.That(lines.TryTake(out line, Timeout), Is.True);
        Assert.That(line, Is.EqualTo("second"));
    }

    /// <summary>
    /// An exception in a handler is reported and must not end the receiver
    /// </summary>
    [Test]
    public void TestReceiveAfterHandlerException()
    {
        using Serial serial = new Serial();
        using BlockingCollection<string> result = new BlockingCollection<string>();
        serial.Error += text => result.Add(text);
        serial.LinesReceived += line =>
        {
            if (line == "throw")
                throw new InvalidOperationException("handler failed");
            result.Add(line);
        };

        ReceiverQueue(serial).Add("throw\r\n");
        ReceiverQueue(serial).Add("next\r\n");

        Assert.That(result.TryTake(out string? text, Timeout), Is.True);
        Assert.That(text, Is.EqualTo("handler failed"));
        Assert.That(result.TryTake(out text, Timeout), Is.True);
        Assert.That(text, Is.EqualTo("next"));
    }

    [Test]
    public void TestSendWithoutPort()
    {
        using Serial serial = new Serial();
        Assert.That(SendAndGetError(serial), Does.Contain("not been opened"));
    }

    [Test]
    public async Task TestUseAfterDispose()
    {
        Serial serial = new Serial();
        serial.Dispose();
        Assert.That(serial.Dispose, Throws.Nothing, "disposing twice is allowed");

        Assert.That(SendAndGetError(serial), Does.Contain(nameof(Serial)));
        Assert.That(await serial.Open("COM_AuroraUnitTests", 9600), Is.False);
    }

    [Test]
    public void TestDisposeInHandler()
    {
        Serial serial = new Serial();
        using ManualResetEventSlim disposed = new ManualResetEventSlim();
        int received = 0;
        serial.LinesReceived += _ =>
        {
            Interlocked.Increment(ref received);
            serial.Dispose();
            disposed.Set();
        };
        BlockingCollection<string> queue = ReceiverQueue(serial);
        queue.Add("first\r\n");

        Assert.That(disposed.Wait(Timeout), Is.True, "Dispose must not block in the handler");
        Assert.That(() => queue.Add("second\r\n"), Throws.InvalidOperationException, "no data is accepted after Dispose");
        Assert.That(received, Is.EqualTo(1));
    }

    /// <summary>
    /// A running receiver thread keeps the instance alive
    /// </summary>
    [Test]
    public void TestDisposeEndsReceiver()
    {
        WeakReference reference = CreateAndDispose();
        Assert.That(() =>
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return reference.IsAlive;
        }, Is.False.After(Timeout, 50), "the receiver thread is still running");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndDispose()
    {
        Serial serial = new Serial();
        serial.Dispose();
        return new WeakReference(serial);
    }

    private static string SendAndGetError(Serial serial)
    {
        using BlockingCollection<string> errors = new BlockingCollection<string>();
        void OnError(string text) => errors.Add(text);
        serial.Error += OnError;
        serial.SendData("data");
        bool reported = errors.TryTake(out string? error, Timeout);
        serial.Error -= OnError;
        Assert.That(reported, Is.True, "error has to be reported");
        return error!;
    }
}
