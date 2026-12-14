using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

public sealed record BackupExecutionResult(
    bool Succeeded,
    IReadOnlyList<BackupRecord> CreatedBackups,
    RestorePointResult? RestorePointResult,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None);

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
