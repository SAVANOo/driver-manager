using System.Text.Json;

namespace DriverManager.Tests.Distribution;

/// <summary>
/// Contrato do manifesto de execução (Rule 7.1): campos obrigatórios, runtime
/// conhecido e scripts referenciados existentes.
/// </summary>
public sealed class SavanoManifestTests
{
    private static readonly string[] KnownRuntimes =
    [
        "web-server", "api", "bridge", "android-app", "static-web"
    ];

    [Fact]
    public void Manifest_HasRequiredFieldsAndKnownRuntime()
    {
        using JsonDocument document = ReadManifest();
        JsonElement root = document.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("id").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("name").GetString()));

        string runtime = root.GetProperty("runtime").GetString()!;
        Assert.Contains(runtime, KnownRuntimes);
    }

    [Fact]
    public void Manifest_ReferencedScriptsExist()
    {
        using JsonDocument document = ReadManifest();
        JsonElement root = document.RootElement;
        string repoRoot = FindRepositoryRoot();

        foreach (string sectionName in new[] { "build", "start" })
        {
            JsonElement section = root.GetProperty(sectionName);
            JsonElement args = section.GetProperty("args");

            string? script = args.EnumerateArray()
                .Select(static arg => arg.GetString())
                .LastOrDefault(static arg => arg is not null && arg.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase));

            Assert.NotNull(script);
            Assert.True(
                File.Exists(Path.Combine(repoRoot, script!.Replace('/', Path.DirectorySeparatorChar))),
                $"Script referenciado não existe: {script}");
        }
    }

    [Fact]
    public void Manifest_DeclaresTraySupportImplementedByDesktop()
    {
        using JsonDocument document = ReadManifest();
        JsonElement root = document.RootElement;

        bool supportsTray = root.TryGetProperty("supportsTrayLaunch", out JsonElement tray) && tray.GetBoolean();
        string repoRoot = FindRepositoryRoot();
        string appCode = File.ReadAllText(
            Path.Combine(repoRoot, "src", "DriverManager.Desktop", "App.xaml.cs"));

        Assert.True(supportsTray, "Tray implementado (PROD-06) deve ser declarado no manifesto.");
        Assert.Contains("new TrayController(mainWindow)", appCode, StringComparison.Ordinal);
        Assert.Contains("--minimized", appCode, StringComparison.Ordinal);
    }

    private static JsonDocument ReadManifest()
    {
        string path = Path.Combine(FindRepositoryRoot(), "savano.app.json");
        return JsonDocument.Parse(File.ReadAllText(path));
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
