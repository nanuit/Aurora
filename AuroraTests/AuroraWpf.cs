using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Aurora.Configs;
using Aurora.Wpf.Behaviors.WindowState;

namespace AuroraUnitTests;

/// <summary>
/// view model used by the xaml of the tests
/// </summary>
public class WindowStateViewModel
{
    public bool StoreWindowState { get; set; } = true;
}

[Apartment(ApartmentState.STA)]
public class AuroraWpf
{
#if NET48
    private const string InteractivityNamespace = "clr-namespace:System.Windows.Interactivity;assembly=System.Windows.Interactivity";
#else
    private const string InteractivityNamespace = "clr-namespace:Microsoft.Xaml.Behaviors;assembly=Microsoft.Xaml.Behaviors";
#endif
    private const string ViewModel = "<Window.DataContext><t:WindowStateViewModel/></Window.DataContext>";
    private const string InactiveViewModel = "<Window.DataContext><t:WindowStateViewModel StoreWindowState=\"False\"/></Window.DataContext>";

    private static readonly string LocalProfile = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // the state is stored in the file <local profile>\<context>\<window title>
    private string m_Context = string.Empty;
    private string m_Title = string.Empty;

    [SetUp]
    public void SetUp()
    {
        m_Context = $"AuroraUnitTests_{Guid.NewGuid():N}";
        m_Title = $"Window_{Guid.NewGuid():N}";
    }

    [TearDown]
    public void TearDown()
    {
        string directory = Path.Combine(LocalProfile, m_Context);
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        Dispatcher.CurrentDispatcher.InvokeShutdown();
    }

    private Window LoadWindow(string dataContext, string? contextAttribute = null)
    {
        contextAttribute ??= $"Context=\"{m_Context}\"";
        return (Window)XamlReader.Parse($@"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:i=""{InteractivityNamespace}""
        xmlns:w=""clr-namespace:Aurora.Wpf.Behaviors.WindowState;assembly=Aurora.Wpf""
        xmlns:t=""clr-namespace:AuroraUnitTests;assembly=AuroraUnitTests""
        Title=""{m_Title}"" Height=""450"" Width=""800"" ShowActivated=""False"" ShowInTaskbar=""False"">
    {dataContext}
    <i:Interaction.Behaviors>
        <w:ManagePositions Activated=""{{Binding StoreWindowState, Mode=TwoWay}}"" {contextAttribute}/>
    </i:Interaction.Behaviors>
</Window>");
    }

    private ConfigJson<StoredWindowState> StateFile(string context)
    {
        ConfigJson<StoredWindowState> file = new ConfigJson<StoredWindowState>(ConfigType.LocalProfile, context, m_Title);
        file.Load();
        return file;
    }

    private void StoreState()
    {
        ConfigJson<StoredWindowState> file = StateFile(m_Context);
        file.Configuration = new StoredWindowState { Height = 400, Width = 640, Top = 120, Left = 100, Stored = true };
        file.Save();
    }

    private static void AssertRestored(Window window)
    {
        Assert.Multiple(() =>
        {
            Assert.That(window.Height, Is.EqualTo(400));
            Assert.That(window.Width, Is.EqualTo(640));
            Assert.That(window.Top, Is.EqualTo(120));
            Assert.That(window.Left, Is.EqualTo(100));
        });
    }

    /// <summary>
    /// The binding is evaluated before the behavior is attached to the window
    /// </summary>
    [Test]
    public void TestRestorePosition()
    {
        StoreState();
        AssertRestored(LoadWindow(ViewModel));
    }

    /// <summary>
    /// The binding is evaluated after the behavior is attached to the window
    /// </summary>
    [Test]
    public void TestRestorePositionLateDataContext()
    {
        StoreState();
        Window window = LoadWindow(string.Empty);
        Assert.That(window.Width, Is.EqualTo(800), "not activated yet");

        window.DataContext = new WindowStateViewModel();
        // evaluate pending bindings
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        AssertRestored(window);
    }

    [Test]
    public void TestNothingStored()
    {
        Window window = LoadWindow(ViewModel);
        Assert.That(window.Height, Is.EqualTo(450));
        Assert.That(window.Width, Is.EqualTo(800));
    }

    [Test]
    public void TestStorePosition()
    {
        Window window = LoadWindow(ViewModel);
        window.Show();
        window.Left = 110;
        window.Top = 130;
        window.Width = 500;
        window.Height = 300;
        window.Close();

        StoredWindowState state = StateFile(m_Context).Configuration;
        Assert.Multiple(() =>
        {
            Assert.That(state.Stored, Is.True);
            Assert.That(state.Left, Is.EqualTo(110));
            Assert.That(state.Top, Is.EqualTo(130));
            Assert.That(state.Width, Is.EqualTo(500));
            Assert.That(state.Height, Is.EqualTo(300));
        });
    }

    [Test]
    public void TestInactive()
    {
        StoreState();
        Window window = LoadWindow(InactiveViewModel);
        Assert.That(window.Width, Is.EqualTo(800), "an inactive behavior must not restore the position");

        window.Show();
        window.Close();
        Assert.That(StateFile(m_Context).Configuration.Width, Is.EqualTo(640), "an inactive behavior must not store the position");
    }

    [Test]
    public void TestWithoutContext()
    {
        const string defaultContext = "WindowState";
        string directory = Path.Combine(LocalProfile, defaultContext);
        // the default directory is shared by the test processes of all target frameworks
        using Mutex mutex = new Mutex(false, "AuroraUnitTests_DefaultContext");
        try
        {
            Assert.That(mutex.WaitOne(TimeSpan.FromSeconds(30)), Is.True, "default directory is in use");
        }
        catch (AbandonedMutexException)
        {
            // a former test process has been killed, the mutex is owned now
        }
        bool existed = Directory.Exists(directory);
        try
        {
            Window window = LoadWindow(ViewModel, string.Empty);
            window.Show();
            window.Close();
            Assert.That(Path.Combine(directory, m_Title), Does.Exist);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                File.Delete(Path.Combine(directory, m_Title));
                if (!existed && !Directory.EnumerateFileSystemEntries(directory).Any())
                    Directory.Delete(directory);
            }
            mutex.ReleaseMutex();
        }
    }
}
