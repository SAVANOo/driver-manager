namespace DriverManager.Core.Models;

/// <summary>
/// Persisted audit entry for an update, local installation, or rollback operation.
/// </summary>
/// <param name="Id">The id value.</param>
/// <param name="DeviceId">The device id value.</param>
/// <param name="DeviceName">The device name value.</param>
/// <param name="PreviousVersion">The previous version value.</param>
/// <param name="NewVersion">The new version value.</param>
/// <param name="BackupPath">The backup path value.</param>
/// <param name="OperationDate">The operation date value.</param>
/// <param name="Status">The status value.</param>
/// <param name="RollbackAvailable">The rollback available value.</param>
/// <param name="Notes">The notes value.</param>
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
