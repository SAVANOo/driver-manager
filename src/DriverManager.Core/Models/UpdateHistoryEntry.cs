namespace DriverManager.Core.Models;

/// <summary>
/// Persisted audit entry for an update, local installation, or rollback operation.
/// </summary>
public sealed record UpdateHistoryEntry(
    long Id,
    string DeviceId,
    string DeviceName,
    string? PreviousVersion,
    string? NewVersion,
    string? BackupPath,
    DateTimeOffset OperationDate,
    OperationStatus Status,
    bool RollbackAvailable,
    string? Notes);
