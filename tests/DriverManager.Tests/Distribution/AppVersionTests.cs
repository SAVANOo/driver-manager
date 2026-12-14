using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using DriverManager.Core;

namespace DriverManager.Tests.Distribution;

/// <summary>
/// ARCH-05: versão única em Directory.Build.props consumida pela CLI, badge da UI
/// e savano.app.json.
/// </summary>
public sealed class AppVersionTests
{
    [Fact]
    public void DirectoryBuildProps_Version_MatchesAppVersion()
    {
        string repoRoot = FindRepositoryRoot();
        XDocument props = XDocument.Load(Path.Combine(repoRoot, "Directory.Build.props"));
        string? propsVersion = props
            .Descendants("Version")
            .Select(static element => element.Value.Trim())
            .FirstOrDefault();

        Assert.False(string.IsNullOrWhiteSpace(propsVersion));
        Assert.Equal(propsVersion, AppVersion.Value);
    }

    [Fact]
    public void SavanoManifest_Version_MatchesAppVersion()
    {
        string path = Path.Combine(FindRepositoryRoot(), "savano.app.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

        Assert.Equal(AppVersion.Value, document.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public void DesktopBadge_UsesAppVersion()
    {
        Assert.Equal($"v{AppVersion.Value} · Desktop", AppVersion.DesktopBadge);
    }

    [Fact]
    public void CliVersion_MatchesAppVersion()
    {
        string baseDir = AppContext.BaseDirectory;
        string exePath = Path.Combine(baseDir, "DriverManager.Cli.exe");
        var startInfo = File.Exists(exePath)
            ? new ProcessStartInfo(exePath, "--version")
            : new ProcessStartInfo("dotnet", $"\"{Path.Combine(baseDir, "DriverManager.Cli.dll")}\" --version");

        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Não foi possível iniciar a CLI.");
        string output = process.StandardOutput.ReadToEnd().Trim();
        process.WaitForExit(15000);

        Assert.Equal(0, process.ExitCode);
        Assert.Equal(AppVersion.CliText, output);
        Assert.Contains(AppVersion.Value, output, StringComparison.Ordinal);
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
