using DriverManager.Core.Models;

namespace DriverManager.Core.Backup;

public sealed record BackupExecutionResult(
    bool Succeeded,
    IReadOnlyList<BackupRecord> CreatedBackups,
    RestorePointResult? RestorePointResult,
    string Message);

/// <summary>
/// Exports installed drivers using pnputil and persists backup metadata.
/// </summary>
public interface IBackupService
{
    Task<BackupExecutionResult> BackupDeviceAsync(
        DeviceInventoryItem item,
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default);

    Task<BackupExecutionResult> BackupAllAsync(
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default);
}
