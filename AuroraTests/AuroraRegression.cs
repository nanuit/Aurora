using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Aurora.Configs;
using Aurora.Math;
using Aurora.Misc.Process;
using Aurora.Misc.Updater;
using Aurora.Wpf;
using Aurora.Wpf.Controls.TreeControl;

namespace AuroraUnitTests;

/// <summary>
/// errors that have been fixed
/// </summary>
public class AuroraRegression
{
    private const int EventTimeout = 10000;

    #region Aurora.Misc
    [Test]
    public void LaunchReportsTimeout()
    {
        // runs for about 2 seconds and ends by itself
        LaunchStatus status = Launch.Execute("ping.exe", "-n 3 127.0.0.1", 200, out _);

        Assert.That(status, Is.EqualTo(LaunchStatus.TIMEOUT));
    }

    [Test]
    public void InstallReportsStartedInstallation()
    {
        using StringReader control = new StringReader("2.0\nhttps://localhost/setup.exe\nping.exe\n-n 2 127.0.0.1");
        Update update = new Update(control, new Version(1, 0));
        using BlockingCollection<string> events = new BlockingCollection<string>();
        update.InstallationComplete += _ => events.Add("complete");
        update.InstallationError += (_, error) => events.Add($"error: {error}");

        update.Install();

        Assert.That(events.TryTake(out string? result, EventTimeout), Is.True, "no event was raised");
        Assert.That(result, Is.EqualTo("complete"));
    }
    #endregion

    #region Aurora.Math
    private const string UpperCase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string LowerCase = "abcdefghijklmnopqrstuvwxyz";

    [Test]
    public void AlphaNumericUsesAllCharacters()
    {
        string missing = MissingCharacters("0123456789" + UpperCase + LowerCase, new Random(1).AlphaNumeric(100000));
        Assert.That(missing, Is.Empty, "characters that never occur");
    }

    [Test]
    public void AlphabetUsesAllCharacters()
    {
        string missing = MissingCharacters(UpperCase + LowerCase, new Random(1).Alphabet(100000));
        Assert.That(missing, Is.Empty, "characters that never occur");
    }

    private static string MissingCharacters(string expected, string text) => new string(expected.Except(text).ToArray());
    #endregion

    #region Aurora.Configs
    public class Settings
    {
        public string Name { get; set; } = "default";
    }

    /// <summary>
    /// The content may stay in the file or be kept in a copy next to it, but it must not be lost
    /// </summary>
    [Test]
    public void SaveKeepsContentOfDamagedFile()
    {
        const string damaged = "{\"Name\": \"important\" ### damaged";
        string directory = Path.Combine(Path.GetTempPath(), $"AuroraUnitTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{{{ " + damaged);
            ConfigJson<Settings> config = new ConfigJson<Settings>(ConfigType.Specific, directory, "settings.json");
            Assert.That(config.Load().Name, Is.EqualTo("default"), "precondition: the file cannot be read");

            config.Save();

            string[] contents = Directory.GetFiles(directory).Select(File.ReadAllText).ToArray();
            Assert.That(contents, Has.Some.Contains(damaged), "the damaged content is lost");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestCase("{\"Name\":\"text\",\"Unknown\":[1,-2.5e3,true,null,{}]}", false)]
    [TestCase("  {\"Name\":\"quote \\\" brace } \"}\r\n", false)]
    [TestCase("", false)]
    [TestCase("{\"Name\":\"text\",\"Unknown\":", true)]
    [TestCase("{\"Name\":\"te", true)]
    [TestCase("{\"Name\":\"text\"", true)]
    [TestCase("{\"Name\":\"text\"} rest", true)]
    [TestCase("\0\0\0\0", true)]
    public void OnlyDamagedFileIsCopied(string content, bool damaged)
    {
        string directory = Path.Combine(Path.GetTempPath(), $"AuroraUnitTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "settings.json"), content);
            ConfigJson<Settings> config = new ConfigJson<Settings>(ConfigType.Specific, directory, "settings.json");
            config.Load();
            Assert.That(Directory.GetFiles(directory), Has.Length.EqualTo(1), "loading does not copy");

            config.Save();
            config.Save();

            string[] copies = Directory.GetFiles(directory, "settings.json.damaged-*");
            Assert.That(copies, Has.Length.EqualTo(damaged ? 1 : 0));
            if (damaged)
                Assert.That(File.ReadAllText(copies[0]), Is.EqualTo(content));
            Assert.That(new ConfigJson<Settings>(ConfigType.Specific, directory, "settings.json").Load().Name, Is.EqualTo(config.Configuration.Name));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
    #endregion

    #region Aurora.Wpf
    [Test, Apartment(ApartmentState.STA)]
    public void ExpandLastColumnFillsGrid()
    {
        ExtendedDataGrid grid = new ExtendedDataGrid { ExpandLastColumn = true, ItemsSource = new[] { new Settings() } };
        ShowHidden(grid, () =>
        {
            Assert.That(grid.Columns, Has.Count.EqualTo(1), "precondition: the column was created");
            // row header and border need some pixels
            Assert.That(grid.Columns[0].ActualWidth, Is.GreaterThan(grid.ActualWidth - 40));
        });
    }

    /// <summary>
    /// the cells and headers have to follow the width of the column at once, not only after the next change of the size
    /// </summary>
    [Test, Apartment(ApartmentState.STA)]
    public void ExpandedColumnIsDrawnInFullWidth([Values(5, 100)] int rows)
    {
        List<Settings> items = Enumerable.Range(0, rows).Select(_ => new Settings()).ToList();
        ExtendedDataGrid grid = new ExtendedDataGrid { ExpandLastColumn = true, AutoGenerateColumns = false, EnableRowVirtualization = true };
        grid.Columns.Add(new DataGridTextColumn { Header = "a", Binding = new System.Windows.Data.Binding("Name"), Width = 100 });
        grid.Columns.Add(new DataGridTextColumn { Header = "b", Binding = new System.Windows.Data.Binding("Name") });
        ShowHidden(grid, () =>
        {
            // the content is loaded later, as in an application
            grid.ItemsSource = items;
            grid.UpdateLayout();
            Check("after loading");
            grid.Width = 400;
            grid.UpdateLayout();
            Check("after a change of the size");
        });

        void Check(string step)
        {
            double width = grid.Columns[1].ActualWidth;
            Assert.That(width, Is.GreaterThan(200), step);
            DataGridCell cell = (DataGridCell)grid.Columns[1].GetCellContent(items[0]).Parent;
            Assert.That(cell.ActualWidth, Is.EqualTo(width).Within(2), $"cell {step}");
        }
    }

    /// <summary>
    /// generated columns are replaced with the content, their widths are computed later by the dispatcher
    /// </summary>
    [Test, Apartment(ApartmentState.STA)]
    public void GeneratedColumnIsDrawnInFullWidth()
    {
        ExtendedDataGrid grid = new ExtendedDataGrid
                                {
                                    ExpandLastColumn = true, AutoScroll = true, ColumnWidth = DataGridLength.SizeToCells, IsReadOnly = true,
                                    ItemsSource = Table(1).DefaultView
                                };
        grid.AutoGeneratingColumn += (_, e) =>
        {
            if (e.PropertyName == "First")
                e.Column.Width = 100;
        };
        ShowHidden(grid, () =>
        {
            Pump();
            foreach (int rows in new[] { 0, 300, 2 })
            {
                grid.ItemsSource = Table(rows).DefaultView;
                Pump();
                double width = grid.Columns[1].ActualWidth;
                Assert.That(width, Is.GreaterThan(400), $"{rows} rows");
                DataGridColumnHeader header = Find<DataGridColumnHeader>(grid).Single(item => item.Column == grid.Columns[1]);
                Assert.That(header.ActualWidth, Is.EqualTo(width).Within(2), $"header with {rows} rows");
                foreach (DataGridCell cell in Find<DataGridCell>(grid).Where(item => item.Column == grid.Columns[1] && item.IsVisible))
                    Assert.That(cell.ActualWidth, Is.EqualTo(width).Within(2), $"cell with {rows} rows");
            }
        });
    }

    private static System.Data.DataTable Table(int rows)
    {
        System.Data.DataTable table = new System.Data.DataTable();
        table.Columns.Add("First");
        table.Columns.Add("Second");
        for (int i = 0; i < rows; i++)
            table.Rows.Add($"{i}", "text");
        return table;
    }

    private static void Pump()
    {
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
                yield return found;
            foreach (T descendant in Find<T>(child))
                yield return descendant;
        }
    }

    /// <summary>
    /// the expanded column must not enlarge the grid itself, if its container adapts to the grid
    /// </summary>
    [Test, Apartment(ApartmentState.STA)]
    public void ExpandLastColumnKeepsSizeOfGrid()
    {
        ExtendedDataGrid grid = new ExtendedDataGrid { ItemsSource = new[] { new Settings() } };
        Border neighbour = new Border { Height = 10, Width = 300 };
        StackPanel content = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, Children = { neighbour, grid } };
        ShowHidden(new ContentControl { Content = content }, () =>
        {
            Assert.That(grid.ActualWidth, Is.EqualTo(300).Within(1));

            grid.ExpandLastColumn = true;
            grid.UpdateLayout();
            Assert.That(grid.Columns[0].ActualWidth, Is.GreaterThan(260), "uses the whole grid");
            Assert.That(grid.ActualWidth, Is.EqualTo(300).Within(1), "same size as without expanding");

            neighbour.Width = 150;
            grid.UpdateLayout();
            Assert.That(grid.ActualWidth, Is.EqualTo(150).Within(1), "follows a smaller container");
            Assert.That(grid.Columns[0].ActualWidth, Is.InRange(110, 150));
        });
    }

    [Test, Apartment(ApartmentState.STA)]
    public void TreeControlIsVisibleWithoutOwnTemplate()
    {
        TreeControl tree = new TreeControl();
        tree.Items.Add(new TreeItem { Header = "page", Content = "content" });
        ShowHidden(tree, () => Assert.That(VisualTreeHelper.GetChildrenCount(tree), Is.GreaterThan(0), "the control shows nothing"));
    }

    [Test, Apartment(ApartmentState.STA)]
    public void ExpandedColumnGrowsWithContent()
    {
        ExtendedDataGrid grid = new ExtendedDataGrid { ExpandLastColumn = true, ItemsSource = new[] { new Settings { Name = new string('x', 500) } } };
        ShowHidden(grid, () => Assert.That(grid.Columns[0].ActualWidth, Is.GreaterThan(grid.ActualWidth * 2), "the content is cut off"));
    }

    [Test, Apartment(ApartmentState.STA)]
    public void ExpandLastColumnFollowsChanges()
    {
        ExtendedDataGrid grid = new ExtendedDataGrid { ExpandLastColumn = true, AutoGenerateColumns = false, ItemsSource = new[] { new Settings() } };
        DataGridTextColumn first = new DataGridTextColumn { Header = "a", Width = 100 };
        DataGridTextColumn second = new DataGridTextColumn { Header = "b", Width = 50, MinWidth = 30 };
        grid.Columns.Add(first);
        grid.Columns.Add(second);
        ShowHidden(grid, () =>
        {
            Assert.That(second.ActualWidth, Is.GreaterThan(400));

            grid.Width = 300;
            grid.UpdateLayout();
            Assert.That(second.ActualWidth, Is.InRange(150, 200), "smaller grid");

            second.DisplayIndex = 0;
            grid.UpdateLayout();
            Assert.That(second.ActualWidth, Is.EqualTo(50).Within(1), "not the last column any more");
            Assert.That(first.ActualWidth, Is.GreaterThan(200), "new last column");

            grid.ExpandLastColumn = false;
            grid.UpdateLayout();
            Assert.That(first.ActualWidth, Is.EqualTo(100).Within(1), "switched off");
            Assert.That(second.MinWidth, Is.EqualTo(30), "original value");
        });
    }

    [Test, Apartment(ApartmentState.STA)]
    public void TreeControlShowsSelectedContent()
    {
        TextBlock firstPage = new TextBlock { Text = "first" };
        TextBlock childPage = new TextBlock();
        childPage.SetBinding(TextBlock.TextProperty, "Name");
        TreeItem parent = new TreeItem { Header = "parent" };
        parent.Items.Add(new TreeItem { Header = "child", Content = childPage });
        TreeControl tree = new TreeControl { DataContext = new Settings() };
        tree.Items.Add(new TreeItem { Header = "page", Content = firstPage });
        tree.Items.Add(parent);
        ShowHidden(tree, () =>
        {
            Assert.That(firstPage.ActualWidth, Is.GreaterThan(0), "the first page is shown");
            Assert.That(Texts(tree), Is.SupersetOf(new[] { "page", "parent", "child" }), "headers");

            tree.SetSelectedIndex(1, 0);
            tree.UpdateLayout();
            Assert.That(tree.SelectedItem.Header, Is.EqualTo("child"));
            Assert.That(childPage.IsVisible && childPage.ActualWidth > 0, Is.True, "the selected page is shown");
            Assert.That(childPage.Text, Is.EqualTo("default"), "data context of the control");
            Assert.That(firstPage.IsVisible, Is.False);

            Assert.That(() => tree.Items.Clear(), Throws.Nothing);
            tree.UpdateLayout();
        });
    }

    private static IEnumerable<string> Texts(DependencyObject parent)
    {
        return Find<TextBlock>(parent).Select(text => text.Text);
    }

    private static void ShowHidden(Control content, Action check)
    {
        Window window = new Window { Width = 600, Height = 300, Left = -5000, Top = -5000, ShowActivated = false, ShowInTaskbar = false, Content = content };
        window.Show();
        try
        {
            window.UpdateLayout();
            check();
        }
        finally
        {
            window.Close();
        }
    }
    #endregion
}
