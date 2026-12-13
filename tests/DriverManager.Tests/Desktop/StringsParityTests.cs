using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante que as strings de UI usadas no code-behind existem em
/// <c>Themes/Strings.xaml</c> e que não há chaves órfãs (Rule 6.3).
/// </summary>
public sealed class StringsParityTests
{
    private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly Regex UsagePattern = new(
        "(?:_strings|Strings)\\.(?:Get|Text|Format|FormatText)\\(\\s*\"([^\"]+)\"",
        RegexOptions.Compiled);

    [Fact]
    public void EveryKeyUsedInCodeBehind_ExistsInStringsDictionary()
    {
        HashSet<string> declared = ReadDeclaredKeys();
        HashSet<string> used = ReadUsedKeys();

        string[] missing = used.Except(declared).OrderBy(static k => k, StringComparer.Ordinal).ToArray();

        Assert.True(missing.Length == 0, $"Chaves ausentes em Themes/Strings.xaml: {string.Join(", ", missing)}");
    }

    [Fact]
    public void EveryDeclaredKey_IsUsedInCodeBehind()
    {
        HashSet<string> declared = ReadDeclaredKeys();
        HashSet<string> used = ReadUsedKeys();

        string[] orphan = declared.Except(used).OrderBy(static k => k, StringComparer.Ordinal).ToArray();

        Assert.True(orphan.Length == 0, $"Chaves sem uso no code-behind: {string.Join(", ", orphan)}");
    }

    [Fact]
    public void CodeBehind_HasNoUserFacingPortugueseLiterals()
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "MainWindow.xaml.cs");
        var offenders = new List<string>();

        foreach (string line in File.ReadLines(path))
        {
            if (Regex.IsMatch(line, "\"[^\"]*[À-ÿ][^\"]*\""))
            {
                offenders.Add(line.Trim());
            }
        }

        Assert.True(offenders.Count == 0, $"Textos PT literais no code-behind:\n{string.Join('\n', offenders)}");
    }

    private static HashSet<string> ReadDeclaredKeys()
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "Themes", "Strings.xaml");
        XDocument document = XDocument.Load(path);

        return document.Root!
            .Elements()
            .Select(element => element.Attribute(XamlNamespace + "Key")?.Value)
            .Where(static key => key is not null)
            .Select(static key => key!)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> ReadUsedKeys()
    {
        string[] roots =
        [
            Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop"),
            Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Core", "Presentation")
        ];
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (string file in roots.SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match match in UsagePattern.Matches(File.ReadAllText(file)))
            {
                keys.Add(match.Groups[1].Value);
            }
        }

        return keys;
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

        throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (DriverManager.sln).");
    }
}
