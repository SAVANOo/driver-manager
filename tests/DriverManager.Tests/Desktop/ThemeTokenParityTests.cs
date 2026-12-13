using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante que os temas Dark/Light e o style guide compartilham os mesmos tokens e
/// cores (fonte única de verdade — UI-04).
/// </summary>
public sealed class ThemeTokenParityTests
{
    private static readonly Regex GuideRow = new(
        "^\\| `(?<token>[A-Za-z0-9]+)` \\| `(?<dark>#[0-9A-Fa-f]{6,8})` \\| `(?<light>#[0-9A-Fa-f]{6,8})` \\|",
        RegexOptions.Compiled | RegexOptions.Multiline);

    [Fact]
    public void DarkAndLightThemes_ExposeTheSameTokens()
    {
        Dictionary<string, string> dark = ReadTheme("DarkTheme.xaml");
        Dictionary<string, string> light = ReadTheme("LightTheme.xaml");

        Assert.Equal(
            dark.Keys.OrderBy(static k => k, StringComparer.Ordinal),
            light.Keys.OrderBy(static k => k, StringComparer.Ordinal));
    }

    [Fact]
    public void StyleGuide_MatchesEveryThemeTokenColor()
    {
        Dictionary<string, string> dark = ReadTheme("DarkTheme.xaml");
        Dictionary<string, string> light = ReadTheme("LightTheme.xaml");
        Dictionary<string, (string Dark, string Light)> guide = ReadStyleGuide();

        foreach ((string token, string darkColor) in dark)
        {
            Assert.True(guide.ContainsKey(token), $"Token '{token}' ausente do style guide.");
            Assert.Equal(darkColor, guide[token].Dark);
            Assert.Equal(light[token], guide[token].Light);
        }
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

    private static Dictionary<string, (string Dark, string Light)> ReadStyleGuide()
    {
        string path = Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md");
        string markdown = File.ReadAllText(path);

        return GuideRow.Matches(markdown)
            .ToDictionary(
                match => match.Groups["token"].Value,
                match => (match.Groups["dark"].Value.ToUpperInvariant(), match.Groups["light"].Value.ToUpperInvariant()));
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
