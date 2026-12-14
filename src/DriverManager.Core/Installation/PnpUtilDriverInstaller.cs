using DriverManager.Core.Models;
using DriverManager.Core.Results;
using DriverManager.Core.System;

namespace DriverManager.Core.Installation;

/// <summary>
/// Installs drivers via Windows Driver Store (pnputil.exe) and official Winget runtime commands.
/// </summary>
public sealed class PnpUtilDriverInstaller : IDriverInstaller
{
    private const int ErrorSuccessRebootRequired = 3010;
    private readonly IProcessRunner _processRunner;

    /// <summary>
    /// Initializes a new instance of <see cref="PnpUtilDriverInstaller"/>.
    /// </summary>
    public PnpUtilDriverInstaller(IProcessRunner processRunner)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
    }

    /// <summary>
    /// Executes the install inf operation asynchronously.
    /// </summary>
    public async Task<InstallExecutionResult> InstallInfAsync(
        string infPath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(infPath))
        {
            return new InstallExecutionResult(false, false, $"Arquivo INF não encontrado: '{infPath}'.", ErrorCode.InstallerInfNotFound);
        }

        ProcessExecutionResult result = await _processRunner.RunAsync(
            "pnputil.exe",
            $"/add-driver \"{infPath}\" /install",
            TimeSpan.FromMinutes(5),
            cancellationToken);

        bool rebootRequired = result.ExitCode == ErrorSuccessRebootRequired;
        bool succeeded = result.Succeeded || rebootRequired;
        string combined = $"{result.StandardOutput}\n{result.StandardError}".Trim();

        return new InstallExecutionResult(succeeded, rebootRequired, combined, succeeded ? ErrorCode.None : ErrorCode.InstallFailed);
    }

    /// <summary>
    /// Executes the install command operation asynchronously.
    /// </summary>
    public async Task<InstallExecutionResult> InstallCommandAsync(
        string commandLine,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return new InstallExecutionResult(false, false, "Comando de instalação vazio.", ErrorCode.InstallerCommandEmpty);
        }

        int spaceIndex = commandLine.IndexOf(' ');
        string fileName = spaceIndex > 0 ? commandLine[..spaceIndex] : commandLine;
        string arguments = spaceIndex > 0 ? commandLine[(spaceIndex + 1)..] : string.Empty;

        ProcessExecutionResult result = await _processRunner.RunAsync(
            fileName,
            arguments,
            TimeSpan.FromMinutes(10),
            cancellationToken);

        bool rebootRequired = result.ExitCode == ErrorSuccessRebootRequired;
        bool succeeded = result.Succeeded || rebootRequired;
        string combined = $"{result.StandardOutput}\n{result.StandardError}".Trim();

        return new InstallExecutionResult(succeeded, rebootRequired, combined, succeeded ? ErrorCode.None : ErrorCode.InstallFailed);
    }

    /// <summary>
    /// Executes the rollback from backup operation asynchronously.
    /// </summary>
    public async Task<InstallExecutionResult> RollbackFromBackupAsync(
        BackupRecord backup,
        CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(backup.BackupDirectory))
        {
            return new InstallExecutionResult(
                false,
                false,
                $"Diretório de backup não encontrado: '{backup.BackupDirectory}'.",
                ErrorCode.InstallerBackupDirectoryNotFound);
        }

        string[] infFiles = Directory.GetFiles(backup.BackupDirectory, "*.inf", SearchOption.AllDirectories);
        if (infFiles.Length == 0)
        {
            return new InstallExecutionResult(
                false,
                false,
                $"Nenhum arquivo .inf encontrado no backup '{backup.BackupDirectory}'.",
                ErrorCode.InstallerBackupNoInf);
        }

        string targetInf = infFiles.FirstOrDefault(p =>
            Path.GetFileName(p).Equals(backup.InfName, StringComparison.OrdinalIgnoreCase))
            ?? infFiles[0];

        return await InstallInfAsync(targetInf, cancellationToken);
    }
}
