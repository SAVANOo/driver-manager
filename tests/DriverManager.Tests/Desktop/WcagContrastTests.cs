using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Auditoria de contraste WCAG AA (UI-10): todos os pares texto/fundo usados na UI
/// devem ter razão >= 4.5:1 nos dois temas e a tabela do style guide deve refletir
/// exatamente os tokens atuais.
/// </summary>
public sealed class WcagContrastTests
{
    private static readonly (string Foreground, string Background)[] UsedPairs =
    [
        ("Text", "Bg"),
        ("Text", "Surface"),
        ("Text", "Surface2"),
        ("Text", "Surface3"),
        ("Text", "AccentSoft"),
        ("Text", "WarnSoft"),
        ("Muted", "Bg"),
        ("Muted", "Surface"),
        ("Muted", "Surface2"),
        ("Muted", "Surface3"),
        ("Muted", "AccentSoft"),
        ("AccentText", "AccentSoft"),
        ("BtnInk", "Accent"),
        ("BtnInk", "AccentHover"),
        ("Ok", "OkSoft"),
        ("Ok", "Surface"),
        ("Ok", "Surface2"),
        ("Warn", "WarnSoft"),
        ("Warn", "Surface2"),
        ("Danger", "DangerSoft"),
        ("Danger", "Surface2"),
    ];

    private static readonly Regex GuideContrastRow = new(
        "^\\| `(?<fg>[A-Za-z0-9]+)` / `(?<bg>[A-Za-z0-9]+)` \\| `(?<dark>[0-9.]+):1` \\| `(?<light>[0-9.]+):1` \\| AA \\|",
        RegexOptions.Compiled | RegexOptions.Multiline);

    [Fact]
    public void EveryUsedTextBackgroundPair_PassesWcagAa_InBothThemes()
    {
        Dictionary<string, string> dark = ReadTheme("DarkTheme.xaml");
        Dictionary<string, string> light = ReadTheme("LightTheme.xaml");

        foreach ((string foreground, string background) in UsedPairs)
        {
            double darkRatio = ContrastRatio(dark[foreground], dark[background]);
            double lightRatio = ContrastRatio(light[foreground], light[background]);

            Assert.True(darkRatio >= 4.5, $"{foreground}/{background} dark = {darkRatio:F2}:1 (< 4.5:1)");
            Assert.True(lightRatio >= 4.5, $"{foreground}/{background} light = {lightRatio:F2}:1 (< 4.5:1)");
        }
    }

    [Fact]
    public void StyleGuideContrastTable_MatchesComputedTokenRatios()
    {
        Dictionary<string, string> dark = ReadTheme("DarkTheme.xaml");
        Dictionary<string, string> light = ReadTheme("LightTheme.xaml");
        string markdown = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md"));

        MatchCollection rows = GuideContrastRow.Matches(markdown);
        Assert.Equal(UsedPairs.Length, rows.Count);

        foreach ((string foreground, string background) in UsedPairs)
        {
            Match? row = rows.Cast<Match>().FirstOrDefault(match =>
                match.Groups["fg"].Value == foreground && match.Groups["bg"].Value == background);
            Assert.NotNull(row);

            double expectedDark = Math.Round(ContrastRatio(dark[foreground], dark[background]), 2, MidpointRounding.AwayFromZero);
            double expectedLight = Math.Round(ContrastRatio(light[foreground], light[background]), 2, MidpointRounding.AwayFromZero);
            double documentedDark = double.Parse(row.Groups["dark"].Value, CultureInfo.InvariantCulture);
            double documentedLight = double.Parse(row.Groups["light"].Value, CultureInfo.InvariantCulture);

            Assert.Equal(expectedDark, documentedDark, 2);
            Assert.Equal(expectedLight, documentedLight, 2);
        }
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
