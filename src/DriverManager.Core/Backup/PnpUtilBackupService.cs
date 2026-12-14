using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using DriverManager.Core.System;

namespace DriverManager.Core.Backup;

/// <summary>
/// Uses pnputil.exe /export-driver to back up installed drivers and records them in <see cref="IStateRepository"/>.
/// </summary>
public sealed class PnpUtilBackupService : IBackupService
{
    private readonly IProcessRunner _processRunner;
    private readonly IStateRepository _repository;
    private readonly IRestorePointService _restorePointService;

    /// <summary>
    /// Initializes a new instance of <see cref="PnpUtilBackupService"/>.
    /// </summary>
    public PnpUtilBackupService(
        IProcessRunner processRunner,
        IStateRepository repository,
        IRestorePointService restorePointService)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _restorePointService = restorePointService ?? throw new ArgumentNullException(nameof(restorePointService));
    }

    /// <summary>
    /// Executes the get default backups root operation.
    /// </summary>
    public static string GetDefaultBackupsRoot()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager", "backups");
    }

    /// <summary>
    /// Executes the backup device operation asynchronously.
    /// </summary>
    public async Task<BackupExecutionResult> BackupDeviceAsync(
        DeviceInventoryItem item,
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default)
    {
        BackupExecutionResult result = await BackupDeviceCoreAsync(item, outputDirectory, createRestorePoint, cancellationToken);
        OperationAudit.Record(
            "backup.device",
            result.Succeeded ? "success" : "failed",
            new Dictionary<string, object?>
            {
                ["infName"] = item.InstalledDriver?.InfName,
                ["createdCount"] = result.CreatedBackups.Count,
                ["restorePointOutcome"] = result.RestorePointResult?.Outcome.ToString()
            });
        return result;
    }

    private async Task<BackupExecutionResult> BackupDeviceCoreAsync(
        DeviceInventoryItem item,
        string? outputDirectory,
        bool createRestorePoint,
        CancellationToken cancellationToken)
    {
        if (item.InstalledDriver is null || string.IsNullOrWhiteSpace(item.InstalledDriver.InfName))
        {
            return new BackupExecutionResult(
                Succeeded: false,
                CreatedBackups: Array.Empty<BackupRecord>(),
                RestorePointResult: null,
                Message: $"Dispositivo '{item.Device.Name}' não possui arquivo .inf instalado para exportação.",
                ErrorCode: ErrorCode.BackupMissingInf);
        }

        RestorePointResult? rpResult = createRestorePoint
            ? await _restorePointService.CreateRestorePointAsync(
                $"DriverManager Backup: {item.Device.Name}",
                cancellationToken)
            : null;

        string infName = item.InstalledDriver.InfName.Trim();
        string targetDir = outputDirectory ?? CreateTimestampedDirectory(Path.GetFileNameWithoutExtension(infName));
        Directory.CreateDirectory(targetDir);

        ProcessExecutionResult exec = await _processRunner.RunAsync(
            "pnputil.exe",
            $"/export-driver {infName} \"{targetDir}\"",
            TimeSpan.FromMinutes(2),
            cancellationToken);

        if (!exec.Succeeded)
        {
            return new BackupExecutionResult(
                Succeeded: false,
                CreatedBackups: Array.Empty<BackupRecord>(),
                RestorePointResult: rpResult,
                Message: $"pnputil falhou ao exportar {infName}: {exec.StandardError} {exec.StandardOutput}".Trim(),
                ErrorCode: ErrorCode.BackupExportFailed);
        }

        var record = new BackupRecord(
            Id: 0,
            DeviceId: item.Device.DeviceId,
            DeviceName: item.Device.Name,
            InfName: infName,
            DriverVersion: item.InstalledDriver.DriverVersion,
            BackupDirectory: targetDir,
            CreatedAt: DateTimeOffset.UtcNow);

        long id = await _repository.AddBackupAsync(record, cancellationToken);
        BackupRecord saved = record with { Id = id };

        return new BackupExecutionResult(
            Succeeded: true,
            CreatedBackups: [saved],
            RestorePointResult: rpResult,
            Message: $"Backup de {infName} salvo em '{targetDir}'.");
    }

    /// <summary>
    /// Executes the backup all operation asynchronously.
    /// </summary>
    public async Task<BackupExecutionResult> BackupAllAsync(
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default)
    {
        BackupExecutionResult result = await BackupAllCoreAsync(outputDirectory, createRestorePoint, cancellationToken);
        OperationAudit.Record(
            "backup.all",
            result.Succeeded ? "success" : "failed",
            new Dictionary<string, object?>
            {
                ["createdCount"] = result.CreatedBackups.Count,
                ["restorePointOutcome"] = result.RestorePointResult?.Outcome.ToString()
            });
        return result;
    }

    private async Task<BackupExecutionResult> BackupAllCoreAsync(
        string? outputDirectory,
        bool createRestorePoint,
        CancellationToken cancellationToken)
    {
        RestorePointResult? rpResult = createRestorePoint
            ? await _restorePointService.CreateRestorePointAsync(
                "DriverManager Full Driver Backup",
                cancellationToken)
            : null;

        string targetDir = outputDirectory ?? CreateTimestampedDirectory("all-drivers");
        Directory.CreateDirectory(targetDir);

        ProcessExecutionResult exec = await _processRunner.RunAsync(
            "pnputil.exe",
            $"/export-driver * \"{targetDir}\"",
            TimeSpan.FromMinutes(5),
            cancellationToken);

        if (!exec.Succeeded)
        {
            return new BackupExecutionResult(
                Succeeded: false,
                CreatedBackups: Array.Empty<BackupRecord>(),
                RestorePointResult: rpResult,
                Message: $"pnputil falhou ao exportar todos os drivers: {exec.StandardError} {exec.StandardOutput}".Trim(),
                ErrorCode: ErrorCode.BackupExportFailed);
        }

        var record = new BackupRecord(
            Id: 0,
            DeviceId: "*",
            DeviceName: "All Third-Party Drivers",
            InfName: "*",
            DriverVersion: null,
            BackupDirectory: targetDir,
            CreatedAt: DateTimeOffset.UtcNow);

        long id = await _repository.AddBackupAsync(record, cancellationToken);
        BackupRecord saved = record with { Id = id };

        return new BackupExecutionResult(
            Succeeded: true,
            CreatedBackups: [saved],
            RestorePointResult: rpResult,
            Message: $"Backup completo salvo em '{targetDir}'.");
    }

    private static string CreateTimestampedDirectory(string label)
    {
        string safeLabel = string.Concat(label.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
        string folderName = $"{DateTime.Now:yyyyMMdd-HHmmss}_{safeLabel}";
        return Path.Combine(GetDefaultBackupsRoot(), folderName);
    }
}
