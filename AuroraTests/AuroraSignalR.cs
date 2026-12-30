// Aurora.SignalR only exists for the .NET Framework
#if NET48
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Aurora.SignalR.Hub;
using Microsoft.AspNet.SignalR;
using SignalRClient = Aurora.SignalR.Client.Client;

namespace AuroraUnitTests;

/// <summary>
/// hub used by the tests
/// </summary>
public class RegressionHub : Aurora.SignalR.Hub.Hub
{
    public int Send(string text)
    {
        Clients.All.Received(text);
        return text.Length;
    }
}

/// <summary>
/// Server in its own application domain: SignalR keeps static data, only a new domain is a real restart
/// </summary>
public class RegressionServer : MarshalByRefObject
{
    public static AppDomain Start(string address, string path)
    {
        AppDomain domain = AppDomain.CreateDomain("RegressionServer", null, AppDomain.CurrentDomain.SetupInformation);
        RegressionServer server = (RegressionServer)domain.CreateInstanceAndUnwrap(typeof(RegressionServer).Assembly.FullName, typeof(RegressionServer).FullName!);
        Assert.That(server.Run(address, path), Is.True, "server has to start");
        return domain;
    }

    public static void Stop(AppDomain domain)
    {
        domain.DoCallBack(Service.Stop);
        AppDomain.Unload(domain);
    }

    public bool Run(string address, string path)
    {
        // the client gives up a lost connection after this time, 6 seconds is the minimum
        GlobalHost.Configuration.DisconnectTimeout = TimeSpan.FromSeconds(6);
        return Service.Start(address, path) != null;
    }
}

public class AuroraSignalR
{
    private const string HubPath = "/RegressionHub";
    private const int EventTimeout = 5000;
    private string m_Address = string.Empty;
    private AppDomain? m_Server;
    private SignalRClient? m_Client;

    [OneTimeSetUp]
    public void StartServer()
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        m_Address = $"http://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}";
        listener.Stop();
        m_Server = RegressionServer.Start(m_Address, HubPath);
    }

    [OneTimeTearDown]
    public void StopServer()
    {
        if (m_Server != null)
            RegressionServer.Stop(m_Server);
    }

    [SetUp]
    public void CreateClient() => m_Client = new SignalRClient(m_Address + HubPath, "RegressionHub") { ConnectionRetryWait = 1 };

    [TearDown]
    public void CloseClient()
    {
        m_Client!.ConnectionRetryWait = 0;
        if (m_Client.IsConnected)
            m_Client.Close();
    }

    [Test]
    public void CloseDoesNotConnectAgain()
    {
        Assert.That(m_Client!.InvokeMethod<int>("Send", "text").Result, Is.EqualTo(4), "precondition: the client is connected");

        m_Client.Close();
        Assert.That(m_Client.IsConnected, Is.False, "precondition: the connection is closed");

        Assert.That(WaitFor(() => m_Client.IsConnected, 4000), Is.False, "the client has connected again by itself");
    }

    [Test]
    public void EventsSurviveRestartOfServer()
    {
        using BlockingCollection<string> received = new BlockingCollection<string>();
        m_Client!.RegisterEvent<string>("Received", text => received.Add(text));
        m_Client.InvokeMethod<int>("Send", "before").Wait();
        Assert.That(received.TryTake(out string? before, EventTimeout) ? before : null, Is.EqualTo("before"), "precondition: the event arrives");

        RegressionServer.Stop(m_Server!);
        m_Server = null;
        // longer than the disconnect timeout: the client has to create a new connection
        Thread.Sleep(9000);
        m_Server = RegressionServer.Start(m_Address, HubPath);
        Assert.That(WaitFor(() => m_Client.IsConnected, 15000), Is.True, "precondition: the client is connected again");

        using BlockingCollection<string> control = new BlockingCollection<string>();
        m_Client.RegisterEvent<string>("Received", text => control.Add(text));
        m_Client.InvokeMethod<int>("Send", "after").Wait();
        Assert.That(control.TryTake(out string? after, EventTimeout) ? after : null, Is.EqualTo("after"), "precondition: the server sends the event");

        Assert.That(received.TryTake(out after, EventTimeout) ? after : null, Is.EqualTo("after"), "the event registered before the restart is lost");
        Assert.That(received.TryTake(out _, 500), Is.False, "the event arrives twice");
    }

    [Test]
    public void DisposedEventIsNotAttachedAgain()
    {
        using BlockingCollection<string> disposed = new BlockingCollection<string>();
        using BlockingCollection<string> received = new BlockingCollection<string>();
        IDisposable registration = m_Client!.RegisterEvent<string>("Received", text => disposed.Add(text));
        m_Client.RegisterEvent<string>("Received", text => received.Add(text));
        registration.Dispose();

        // the next call creates a new connection
        m_Client.Close();
        m_Client.InvokeMethod<int>("Send", "text").Wait();

        Assert.That(received.TryTake(out string? text, EventTimeout) ? text : null, Is.EqualTo("text"));
        Assert.That(disposed.TryTake(out _, 500), Is.False);
    }

    [Test]
    public void CloseWithoutConnection() => Assert.That(() => m_Client!.Close(), Throws.Nothing);

    private static bool WaitFor(Func<bool> condition, int timeout)
    {
        Stopwatch watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeout)
        {
            if (condition())
                return true;
            Thread.Sleep(50);
        }
        return condition();
    }
}
#endif
