using System.Diagnostics;
using DriverManager.Core;

namespace DriverManager.Tests.Distribution;

/// <summary>
/// DIST-06: CHANGELOG.md e notas de release geradas a partir de conventional commits,
/// publicadas por scripts/publish.ps1 no pacote de release.
/// </summary>
public sealed class ReleaseNotesTests
{
    [Fact]
    public void Changelog_DocumentsCurrentVersionWithConventionalSections()
    {
        string changelog = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CHANGELOG.md"));

        Assert.Contains($"## [{AppVersion.Value}]", changelog, StringComparison.Ordinal);
        Assert.Contains("### Added", changelog, StringComparison.Ordinal);
        Assert.Contains("### Fixed", changelog, StringComparison.Ordinal);
        Assert.Contains("DIST-05", changelog, StringComparison.Ordinal);
    }

    [Fact]
    public void PublishScript_PublishesGeneratedReleaseNotes()
    {
        string repoRoot = FindRepositoryRoot();
        string publishScript = File.ReadAllText(Path.Combine(repoRoot, "scripts", "publish.ps1"));
        string distributionDoc = File.ReadAllText(Path.Combine(repoRoot, "docs", "distribution.md"));

        Assert.Contains("release-notes.ps1", publishScript, StringComparison.Ordinal);
        Assert.Contains("release-notes.md", publishScript, StringComparison.Ordinal);
        Assert.Contains("releaseNotes", publishScript, StringComparison.Ordinal);
        Assert.Contains("CHANGELOG.md", distributionDoc, StringComparison.Ordinal);
        Assert.Contains("release-notes.md", distributionDoc, StringComparison.Ordinal);
    }

    [Fact]
    public void Script_GeneratesGroupedNotesAndUpdatesChangelogIdempotently()
    {
        string repoRoot = FindRepositoryRoot();
        string scriptPath = Path.Combine(repoRoot, "scripts", "release-notes.ps1");
        string tempRoot = Path.Combine(Path.GetTempPath(), $"dm-release-notes-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            RunGit(tempRoot, "init");
            RunGit(tempRoot, "config", "user.email", "tests@example.com");
            RunGit(tempRoot, "config", "user.name", "Driver Manager Tests");
            Commit(tempRoot, "feat(core): adiciona recurso");
            Commit(tempRoot, "fix(cli): corrige falha");
            Commit(tempRoot, "feat(api)!: quebra contrato");
            Commit(tempRoot, "docs: atualiza guia");
            Commit(tempRoot, "chore(playbook): ruido ignorado");
            Commit(tempRoot, "commit sem convencao");

            string notesPath = Path.Combine(tempRoot, "release-notes.md");
            string changelogPath = Path.Combine(tempRoot, "CHANGELOG.md");

            string[] arguments =
            [
                "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", scriptPath,
                "-RepositoryRoot", tempRoot,
                "-Version", "9.9.9",
                "-Date", "2026-01-02",
                "-OutputPath", notesPath,
                "-ChangelogPath", changelogPath
            ];

            (int exitCode, string output, string error) = RunProcess("powershell.exe", arguments);
            Assert.True(exitCode == 0, $"release-notes.ps1 falhou ({exitCode}): {output}\n{error}");

            string notes = File.ReadAllText(notesPath);
            Assert.Contains("## [9.9.9] - 2026-01-02", notes, StringComparison.Ordinal);
            Assert.Contains("### Added", notes, StringComparison.Ordinal);
            Assert.Contains("**core:** adiciona recurso", notes, StringComparison.Ordinal);
            Assert.Contains("### Fixed", notes, StringComparison.Ordinal);
            Assert.Contains("**cli:** corrige falha", notes, StringComparison.Ordinal);
            Assert.Contains("### Breaking Changes", notes, StringComparison.Ordinal);
            Assert.Contains("**api:** quebra contrato", notes, StringComparison.Ordinal);
            Assert.Contains("### Documentation", notes, StringComparison.Ordinal);
            Assert.Contains("- atualiza guia", notes, StringComparison.Ordinal);
            Assert.DoesNotContain("ruido ignorado", notes, StringComparison.Ordinal);
            Assert.DoesNotContain("commit sem convencao", notes, StringComparison.Ordinal);

            (exitCode, output, error) = RunProcess("powershell.exe", arguments);
            Assert.True(exitCode == 0, $"release-notes.ps1 (2a execucao) falhou ({exitCode}): {output}\n{error}");

            string changelog = File.ReadAllText(changelogPath);
            Assert.Equal(1, CountOccurrences(changelog, "## [9.9.9]"));
            Assert.Contains("Formato baseado em Keep a Changelog", changelog, StringComparison.Ordinal);
        }
        finally
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(tempRoot, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                Directory.Delete(tempRoot, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Limpeza best-effort de diretorio temporario.
            }
        }
    }

    private static void Commit(string workingDirectory, string message)
    {
        RunGit(workingDirectory, "commit", "--allow-empty", "-m", message);
    }

    private static void RunGit(string workingDirectory, params string[] arguments)
    {
        string[] fullArguments = ["-c", "core.autocrlf=false", .. arguments];
        (int exitCode, string output, string error) = RunProcess("git", fullArguments, workingDirectory);
        Assert.True(exitCode == 0, $"git {string.Join(' ', arguments)} falhou ({exitCode}): {output}\n{error}");
    }

    private static (int ExitCode, string Output, string Error) RunProcess(
        string fileName,
        string[] arguments,
        string? workingDirectory = null)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        if (workingDirectory is not null)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Nao foi possivel iniciar {fileName}.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(30000), $"{fileName} excedeu o timeout.");
        return (process.ExitCode, output, error);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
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
