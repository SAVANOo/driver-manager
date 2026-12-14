using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante os raios concêntricos únicos (UI-13): tokens 12/10/8/6 declarados em
/// Controls.xaml e nenhum valor literal de CornerRadius nos XAML do Desktop.
/// </summary>
public sealed class RadiusTokenTests
{
    private static readonly string[] ExpectedTokens =
    [
        "RadiusWindow",
        "RadiusCard",
        "RadiusControl",
        "RadiusBadge",
        "RadiusWindowTop",
        "RadiusWindowBottom"
    ];

    private static readonly Regex LiteralCornerRadius = new(
        "CornerRadius\\s*=\\s*\"(?![{]StaticResource)[^\"]+\"",
        RegexOptions.Compiled);

    [Fact]
    public void ControlsXaml_DeclaresConcentricRadiusTokens()
    {
        XDocument document = XDocument.Load(Path.Combine(DesktopDirectory(), "Themes", "Controls.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        HashSet<string> radii = document.Root!
            .Elements()
            .Where(static element => element.Name.LocalName == "CornerRadius")
            .Select(element => element.Attribute(x + "Key")!.Value)
            .ToHashSet(StringComparer.Ordinal);

        foreach (string token in ExpectedTokens)
        {
            Assert.Contains(token, radii);
        }
    }

    [Fact]
    public void DesktopXaml_UsesOnlyRadiusTokens()
    {
        var offenders = new List<string>();

        foreach (string file in Directory.EnumerateFiles(DesktopDirectory(), "*.xaml", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            string[] lines = File.ReadAllLines(file);
            for (int index = 0; index < lines.Length; index++)
            {
                if (LiteralCornerRadius.IsMatch(lines[index]))
                {
                    offenders.Add($"{Path.GetFileName(file)}:{index + 1}: {lines[index].Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0, $"CornerRadius literal encontrado:\n{string.Join('\n', offenders)}");
    }

    [Fact]
    public void StyleGuide_DocumentsConcentricRadiusTokens()
    {
        string guide = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md"));

        Assert.Contains("RadiusWindow", guide, StringComparison.Ordinal);
        Assert.Contains("RadiusCard", guide, StringComparison.Ordinal);
        Assert.Contains("RadiusControl", guide, StringComparison.Ordinal);
        Assert.Contains("RadiusBadge", guide, StringComparison.Ordinal);
    }

    private static string DesktopDirectory()
    {
        return Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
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
