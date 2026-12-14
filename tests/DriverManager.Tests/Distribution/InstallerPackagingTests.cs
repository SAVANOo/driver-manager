namespace DriverManager.Tests.Distribution;

/// <summary>
/// DIST-05: empacotador Inno Setup com upgrade limpo e desinstalacao que
/// preserva os dados do usuario em %LOCALAPPDATA%\DriverManager.
/// </summary>
public sealed class InstallerPackagingTests
{
    private static readonly string[] DataDirectoryReferences =
    [
        "{localappdata}\\DriverManager",
        "{userappdata}\\DriverManager",
        "%LOCALAPPDATA%\\DriverManager"
    ];

    [Fact]
    public void Iss_InstallsPerUserIntoPrograms_WithStableAppIdAndCleanUpgrade()
    {
        string iss = ReadIss();

        Assert.Contains("#define MyAppId \"{{6A9B0E1C-4C7E-4D20-A3B5-2F8A1C9D4E77}\"", iss, StringComparison.Ordinal);
        Assert.Contains("AppId={#MyAppId}", iss, StringComparison.Ordinal);
        Assert.Contains("DefaultDirName={localappdata}\\Programs\\DriverManager", iss, StringComparison.Ordinal);
        Assert.Contains("PrivilegesRequired=lowest", iss, StringComparison.Ordinal);
        Assert.Contains("UsePreviousAppDir=yes", iss, StringComparison.Ordinal);
        Assert.Contains("CloseApplications=yes", iss, StringComparison.Ordinal);
        Assert.Contains("OutputBaseFilename=DriverManager-Setup-{#MyAppVersion}", iss, StringComparison.Ordinal);
    }

    [Fact]
    public void Iss_PackagesDesktopAndCliBinaries()
    {
        string iss = ReadIss();

        Assert.Contains(
            "Source: \"{#SourceRoot}\\Desktop\\DriverManager.exe\"; DestDir: \"{app}\"",
            iss,
            StringComparison.Ordinal);
        Assert.Contains(
            "Source: \"{#SourceRoot}\\Cli\\DriverManager.Cli.exe\"; DestDir: \"{app}\"",
            iss,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Iss_UninstallDoesNotReferenceUserDataDirectory()
    {
        string directives = string.Join(
            "\n",
            ReadIss()
                .Split('\n')
                .Where(static line => !line.TrimStart().StartsWith(';')));

        Assert.DoesNotContain("[UninstallDelete]", directives, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("[UninstallRun]", directives, StringComparison.OrdinalIgnoreCase);

        foreach (string reference in DataDirectoryReferences)
        {
            Assert.DoesNotContain(reference, directives, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void BuildScript_UsesIsccAndVersionedOutput()
    {
        string script = ReadRepoFile("scripts", "build-installer.ps1");

        Assert.Contains("ISCC.exe", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DriverManager.iss", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DriverManager-Setup-$Version.exe", script, StringComparison.Ordinal);
        Assert.Contains("installer\\DriverManager.iss", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LifecycleScript_CoversInstallUpgradeUninstallAndDataPreservation()
    {
        string script = ReadRepoFile("scripts", "verify-installer-lifecycle.ps1");

        Assert.Contains("VersionOld", script, StringComparison.Ordinal);
        Assert.Contains("VersionNew", script, StringComparison.Ordinal);
        Assert.Contains("DisplayVersion", script, StringComparison.Ordinal);
        Assert.Contains("unins000.exe", script, StringComparison.Ordinal);
        Assert.Contains("%LOCALAPPDATA%\\DriverManager", script, StringComparison.Ordinal);
        Assert.Contains("installer-lifecycle-sentinel-", script, StringComparison.Ordinal);
        Assert.Contains("Get-DirectorySnapshot", script, StringComparison.Ordinal);
    }

    private static string ReadIss()
    {
        return ReadRepoFile("installer", "DriverManager.iss");
    }

    private static string ReadRepoFile(params string[] relativeSegments)
    {
        string path = Path.Combine([FindRepositoryRoot(), .. relativeSegments]);
        Assert.True(File.Exists(path), $"Arquivo nao encontrado: {path}");
        return File.ReadAllText(path);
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
