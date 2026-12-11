namespace DriverManager.Core.Models;

/// <summary>
/// Metadata about an exported driver backup created prior to an update or manually.
/// </summary>
public sealed record BackupRecord(
    long Id,
    string DeviceId,
    string DeviceName,
    string InfName,
    string? DriverVersion,
    string BackupDirectory,
    DateTimeOffset CreatedAt);
