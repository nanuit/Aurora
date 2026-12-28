using System.Collections.Concurrent;
using System.Diagnostics;
using Aurora.IO.NamedPipe;

namespace AuroraUnitTests;


public class AuroraIoTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private string m_PipeName = string.Empty;
    private BlockingCollection<string[]> m_Received = new();

    [SetUp]
    public void SetUp()
    {
        // unique per test, a started server can not be stopped and keeps its pipe until the process ends
        m_PipeName = $"AuroraUnitTests_{Guid.NewGuid():N}";
        m_Received = new BlockingCollection<string[]>();
    }

    private void InitServer()
    {
        BlockingCollection<string[]> received = m_Received;
        Server<string[]> srv = new Server<string[]>(m_PipeName);
        srv.ClientMessageReceived += message => received.Add(message);
        Assert.That(srv.Start(), Is.True, "server has to start");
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
        Assert.That(new Server<string[]>(m_PipeName).Start(), Is.False, "a second server must not start on the same pipe");

        ClientSent(@"c:\log\Safe\Ba.Config.log");
        AssertReceived(@"c:\log\Safe\Ba.Config.log");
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
