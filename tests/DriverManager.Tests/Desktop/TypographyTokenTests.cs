using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante a escala tipográfica única (TYPE-03): tokens declarados em Controls.xaml
/// e nenhum tamanho literal/fracionário nos XAML do Desktop.
/// </summary>
public sealed class TypographyTokenTests
{
    private static readonly string[] ExpectedTokens =
    [
        "FontSizeCaption",
        "FontSizeBody",
        "FontSizeTitle",
        "FontSizeDisplay"
    ];

    private static readonly Regex LiteralFontSize = new(
        "FontSize\\s*=\\s*\"[0-9]",
        RegexOptions.Compiled);

    [Fact]
    public void ControlsXaml_DeclaresTheFourFontScaleTokens()
    {
        XDocument document = XDocument.Load(Path.Combine(DesktopDirectory(), "Themes", "Controls.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        HashSet<string> doubles = document.Root!
            .Elements()
            .Where(static element => element.Name.LocalName == "Double")
            .Select(element => element.Attribute(x + "Key")!.Value)
            .ToHashSet(StringComparer.Ordinal);

        foreach (string token in ExpectedTokens)
        {
            Assert.Contains(token, doubles);
        }
    }

    [Fact]
    public void DesktopXaml_HasNoLiteralOrFractionalFontSizes()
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
                if (LiteralFontSize.IsMatch(lines[index]))
                {
                    offenders.Add($"{Path.GetFileName(file)}:{index + 1}: {lines[index].Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0, $"FontSize literal encontrado:\n{string.Join('\n', offenders)}");
    }

    private static string DesktopDirectory()
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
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
