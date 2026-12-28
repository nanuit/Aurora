using System.Globalization;
using System.Reflection;
using System.Text;
using Aurora.Misc;
using Aurora.Misc.Application;
using Aurora.Misc.String;
using Microsoft.Win32;

namespace AuroraUnitTests;
public class AuroraMisc
{
    [Test]
    public void TestTheme()
    {
        object? appsUseLightTheme = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", null);
        Theme.WindowsTheme expected = appsUseLightTheme is 0 ? Theme.WindowsTheme.Dark : Theme.WindowsTheme.Light;

        List<Theme.WindowsTheme> notified = new();
        Theme theme = new Theme();
        theme.WindowsThemeChanged += newTheme => notified.Add(newTheme);

        Assert.That(theme.WatchTheme(), Is.EqualTo(expected));
        Assert.That(theme.CurrentWindowsTheme, Is.EqualTo(expected));
        Assert.That(notified, Is.EqualTo(new[] { expected }), "the current theme has to be reported once");
    }

    [Test]
    public void TestCustomBuildDate()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        // timestamp as written into the assembly by the project file
        string raw = (string)assembly.GetCustomAttributesData()
                                     .Single(data => data.AttributeType == typeof(BuildDateAttribute))
                                     .ConstructorArguments[0].Value!;
        DateTime expectedUtc = DateTimeOffset.ParseExact(raw, "u", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).UtcDateTime;

        Assert.That(assembly.GetCustomAssemblyLinkDateUtc(), Is.EqualTo(expectedUtc));
        Assert.That(assembly.GetCustomAssemblyLinkDateLocal(), Is.EqualTo(expectedUtc.ToLocalTime()));
    }

    [Test]
    public void TestStringExtension()
    {
        byte[] byteArray = { 36, 37, 10, 45, 66, 13, 45, 67 };
        const string expected = @"$%\x0A-B\x0D-C";
        Assert.That(byteArray.StringFromByte(), Is.EqualTo(expected));
        Assert.That(Encoding.UTF8.GetString(byteArray).StringFromByte(), Is.EqualTo(expected));

        const string readable = @"\x3tReddref\x4";
        Assert.That(readable.StringFromByte(), Is.EqualTo(readable), "readable text must stay unchanged");
    }
}
