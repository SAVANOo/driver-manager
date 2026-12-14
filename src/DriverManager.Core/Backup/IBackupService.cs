using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Exports installed drivers using pnputil and persists backup metadata.
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// Executes the backup device operation asynchronously.
    /// </summary>
    Task<BackupExecutionResult> BackupDeviceAsync(
        DeviceInventoryItem item,
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the backup all operation asynchronously.
    /// </summary>
    Task<BackupExecutionResult> BackupAllAsync(
        string? outputDirectory = null,
        bool createRestorePoint = true,
        CancellationToken cancellationToken = default);
}
