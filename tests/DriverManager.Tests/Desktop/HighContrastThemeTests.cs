using System.Globalization;
using System.Xml.Linq;
using DriverManager.Desktop.Themes;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante o tema alternativo de Alto Contraste (A11Y-04): prioridade sobre a
/// preferência salva, reação a SystemParameters.HighContrast e contraste AA/AAA.
/// </summary>
[Collection("ThemeManager")]
public sealed class HighContrastThemeTests : IDisposable
{
    private readonly Func<string> _originalWindowsReader = ThemeManager.WindowsThemeReader;
    private readonly Func<bool> _originalHighContrastReader = ThemeManager.HighContrastReader;

    public HighContrastThemeTests()
    {
        ThemeManager.WindowsThemeReader = static () => "dark";
        ThemeManager.HighContrastReader = static () => false;
    }

    public void Dispose()
    {
        ThemeManager.WindowsThemeReader = _originalWindowsReader;
        ThemeManager.HighContrastReader = _originalHighContrastReader;
        ThemeManager.ApplyTheme("dark");
    }

    [Fact]
    public void ApplyTheme_WhenWindowsHighContrastIsOn_OverridesSavedPreference()
    {
        ThemeManager.HighContrastReader = static () => true;

        ThemeManager.ApplyTheme("light");

        Assert.Equal("light", ThemeManager.Preference);
        Assert.Equal(ThemeManager.HighContrastPreference, ThemeManager.CurrentTheme);
    }

    [Fact]
    public void RefreshSystemTheme_TogglesIntoAndOutOfHighContrast()
    {
        bool highContrast = false;
        ThemeManager.HighContrastReader = () => highContrast;
        ThemeManager.ApplyTheme("dark");
        Assert.Equal("dark", ThemeManager.CurrentTheme);

        highContrast = true;
        Assert.True(ThemeManager.RefreshSystemTheme());
        Assert.Equal(ThemeManager.HighContrastPreference, ThemeManager.CurrentTheme);

        highContrast = false;
        Assert.True(ThemeManager.RefreshSystemTheme());
        Assert.Equal("dark", ThemeManager.CurrentTheme);
    }

    [Fact]
    public void HighContrastTheme_ExposesSameTokensAsDarkTheme()
    {
        Dictionary<string, string> dark = ReadTheme("DarkTheme.xaml");
        Dictionary<string, string> highContrast = ReadTheme("HighContrastTheme.xaml");

        Assert.Equal(
            dark.Keys.OrderBy(static k => k, StringComparer.Ordinal),
            highContrast.Keys.OrderBy(static k => k, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Text", "Bg")]
    [InlineData("Text", "Surface")]
    [InlineData("Text", "Surface2")]
    [InlineData("Text", "Surface3")]
    [InlineData("Text", "AccentSoft")]
    [InlineData("Text", "WarnSoft")]
    [InlineData("Muted", "Bg")]
    [InlineData("Muted", "Surface")]
    [InlineData("Muted", "Surface2")]
    [InlineData("Muted", "Surface3")]
    [InlineData("Muted", "AccentSoft")]
    [InlineData("AccentText", "AccentSoft")]
    [InlineData("BtnInk", "Accent")]
    [InlineData("BtnInk", "AccentHover")]
    [InlineData("Ok", "OkSoft")]
    [InlineData("Ok", "Surface")]
    [InlineData("Ok", "Surface2")]
    [InlineData("Warn", "WarnSoft")]
    [InlineData("Warn", "Surface2")]
    [InlineData("Danger", "DangerSoft")]
    [InlineData("Danger", "Surface2")]
    public void HighContrastTextBackgroundPairs_MeetWcagAaa(string foreground, string background)
    {
        Dictionary<string, string> theme = ReadTheme("HighContrastTheme.xaml");

        double ratio = ContrastRatio(theme[foreground], theme[background]);

        Assert.True(ratio >= 7.0, $"{foreground}/{background} high contrast = {ratio:F2}:1 (< 7:1)");
    }

    [Fact]
    public void AppStartup_SubscribesToSystemHighContrastChanges()
    {
        string app = File.ReadAllText(DesktopFile("App.xaml.cs"));
        string themeManager = File.ReadAllText(DesktopFile("Themes", "ThemeManager.cs"));

        Assert.Contains("SystemParameters.StaticPropertyChanged", app, StringComparison.Ordinal);
        Assert.Contains("nameof(SystemParameters.HighContrast)", app, StringComparison.Ordinal);
        Assert.Contains("SystemParameters.HighContrast", themeManager, StringComparison.Ordinal);
        Assert.Contains("HighContrastTheme.xaml", themeManager, StringComparison.Ordinal);
    }

    [Fact]
    public void StyleGuide_DocumentsHighContrastTheme()
    {
        string guide = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md"));

        Assert.Contains("HighContrastTheme.xaml", guide, StringComparison.Ordinal);
        Assert.Contains("SystemParameters.HighContrast", guide, StringComparison.Ordinal);
    }

    private static double ContrastRatio(string firstHex, string secondHex)
    {
        double first = RelativeLuminance(firstHex);
        double second = RelativeLuminance(secondHex);
        double lighter = Math.Max(first, second);
        double darker = Math.Min(first, second);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        string value = hex.TrimStart('#');
        double[] channels =
        [
            ParseChannel(value, 0),
            ParseChannel(value, 2),
            ParseChannel(value, 4),
        ];
        return (0.2126 * channels[0]) + (0.7152 * channels[1]) + (0.0722 * channels[2]);
    }

    private static double ParseChannel(string hex, int offset)
    {
        double channel = int.Parse(hex.AsSpan(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    private static Dictionary<string, string> ReadTheme(string fileName)
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "Themes", fileName);
        XDocument document = XDocument.Load(path);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        return document.Root!
            .Elements()
            .Where(static element => element.Name.LocalName == "SolidColorBrush")
            .ToDictionary(
                element => element.Attribute(x + "Key")!.Value.Replace("Brush", string.Empty, StringComparison.Ordinal),
                element => element.Attribute("Color")!.Value.ToUpperInvariant());
    }

    private static string DesktopFile(params string[] relativeParts)
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
        foreach (string part in relativeParts)
        {
            path = Path.Combine(path, part);
        }

        return path;
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
