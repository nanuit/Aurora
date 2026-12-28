using System.Collections.Concurrent;
using System.Diagnostics;
using Aurora.IO.NamedPipe;

namespace AuroraUnitTests;


public class AuroraIoTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private string m_PipeName = string.Empty;
    private Server<string[]>? m_Server;
    private BlockingCollection<string[]> m_Received = new();

    [SetUp]
    public void SetUp()
    {
        m_PipeName = $"AuroraUnitTests_{Guid.NewGuid():N}";
        m_Received = new BlockingCollection<string[]>();
        m_Server = null;
    }

    [TearDown]
    public void TearDown()
    {
        // a waiting server would block unloading the test domain on .NET Framework
        m_Server?.Stop();
    }

    private Server<string[]> InitServer()
    {
        BlockingCollection<string[]> received = m_Received;
        Server<string[]> srv = new Server<string[]>(m_PipeName);
        srv.ClientMessageReceived += message => received.Add(message);
        m_Server = srv;
        Assert.That(srv.Start(), Is.True, "server has to start");
        Assert.That(srv.IsRunning, Is.True);
        return srv;
    }

    /// <summary>
    /// The client only waits 100 ms for the pipe, retry until the server is ready for the next connection
    /// </summary>
    private void ClientSent(params string[] data)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            Client<string[]> clnt = new Client<string[]>(m_PipeName);
            if (clnt.Start())
            {
                clnt.Send(data);
                clnt.Stop();
                return;
            }
        }
        Assert.Fail("client could not connect to the server");
    }

    private void AssertReceived(params string[] expected)
    {
        Assert.That(m_Received.TryTake(out string[]? message, Timeout), Is.True, "no message received");
        Assert.That(message, Is.EqualTo(expected));
    }

    [Test]
    public void TestClient()
    {
        Client<string[]> clnt = new Client<string[]>(m_PipeName);
        Assert.That(clnt.Start(), Is.False, "client must not connect without a server");
    }

    [Test]
    public void TestServer()
    {
        InitServer();
        Server<string[]> second = new Server<string[]>(m_PipeName);
        Assert.That(second.Start(), Is.False, "a second server must not start on the same pipe");
        Assert.That(second.IsRunning, Is.False);

        ClientSent(@"c:\log\Safe\Ba.Config.log");
        AssertReceived(@"c:\log\Safe\Ba.Config.log");
    }

    [Test]
    public void TestServerStop()
    {
        Server<string[]> srv = InitServer();
        Assert.That(srv.Start(), Is.False, "server is already running");

        Assert.That(srv.Stop(), Is.True, "waiting server has to stop");
        Assert.That(srv.IsRunning, Is.False);
        Assert.That(new Client<string[]>(m_PipeName).Start(), Is.False, "pipe has to be released");
        Assert.That(srv.Stop(), Is.True, "stopping twice is allowed");

        Assert.That(srv.Start(), Is.True, "server has to be restartable");
        ClientSent("restarted");
        AssertReceived("restarted");
    }

    [Test]
    public void TestServerStopNotStarted()
    {
        Assert.That(new Server<string[]>(m_PipeName).Stop(), Is.True);
    }

    /// <summary>
    /// Stop at different moments while the server starts to wait or to read, repeated to find lost cancellations
    /// </summary>
    [Test]
    public void TestServerStopImmediately([Values] bool connectClient)
    {
        for (int i = 0; i < 300; i++)
        {
            Server<string[]> srv = new Server<string[]>(m_PipeName);
            Assert.That(srv.Start(), Is.True, $"start {i}");
            Client<string[]>? clnt = null;
            if (connectClient)
            {
                clnt = new Client<string[]>(m_PipeName);
                Assert.That(clnt.Start(), Is.True, $"connect {i}");
            }
            Thread.SpinWait(i * 20);
            bool stopped = srv.Stop();
            clnt?.Stop();
            Assert.That(stopped, Is.True, $"stop {i}");
        }
    }

    [Test]
    public void TestServerStopWithConnectedClient()
    {
        Server<string[]> srv = InitServer();
        Client<string[]> clnt = new Client<string[]>(m_PipeName);
        Assert.That(clnt.Start(), Is.True);
        try
        {
            Assert.That(srv.Stop(), Is.True, "a silent client must not block the server");
            Assert.That(srv.IsRunning, Is.False);
        }
        finally
        {
            clnt.Stop();
        }
    }

    [Test]
    public void TestServerStopInHandler()
    {
        Server<string[]> srv = InitServer();
        BlockingCollection<bool> stopResult = new();
        srv.ClientMessageReceived += _ => stopResult.Add(srv.Stop());

        ClientSent("stop");
        Assert.That(stopResult.TryTake(out bool stopped, Timeout), Is.True, "Stop must not block in the handler");
        Assert.That(stopped, Is.False, "the handler is still running");
        Assert.That(() => srv.IsRunning, Is.False.After(5000, 20), "server has to end after the handler");
    }

    /// <summary>
    /// The server reads blocks of 1024 bytes, longer messages have to be put together again
    /// </summary>
    [TestCase(1000)]
    [TestCase(5000)]
    [TestCase(200000)]
    public void TestLongMessage(int length)
    {
        InitServer();
        // characters with one to three bytes, so that blocks also end within a character
        string text = string.Concat(Enumerable.Repeat("aß€", length / 3 + 1)).Substring(0, length);

        ClientSent(text, "end");
        AssertReceived(text, "end");
        ClientSent("next");
        AssertReceived("next");
        Assert.That(m_Received, Is.Empty, "a long message must be received only once");
    }

    [Test]
    public void TestMessageAroundBlockSize()
    {
        InitServer();
        for (int length = 1010; length <= 1030; length++)
        {
            string text = new string('x', length);
            ClientSent(text);
            AssertReceived(text);
        }
    }

    [Test]
    public void TestAll()
    {
        InitServer();

        string[] first = { @"c:\log\Safe\Ba.Configß.log", @"c:\log\Safe\Ba.AdminBrokerä.log" };
        ClientSent(first);
        AssertReceived(first);

        string[] second = { @"c:\log\Safe\Ba.Config1.log", @"c:\log\Safe\Ba.AdminBroker1.log" };
        ClientSent(second);
        AssertReceived(second);

        Assert.That(m_Received, Is.Empty, "every message must be received only once");
    }
}
