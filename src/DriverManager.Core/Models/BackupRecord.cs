namespace DriverManager.Core.Models;

/// <summary>
/// Metadata about an exported driver backup created prior to an update or manually.
/// </summary>
/// <param name="Id">The id value.</param>
/// <param name="DeviceId">The device id value.</param>
/// <param name="DeviceName">The device name value.</param>
/// <param name="InfName">The inf name value.</param>
/// <param name="DriverVersion">The driver version value.</param>
/// <param name="BackupDirectory">The backup directory value.</param>
/// <param name="CreatedAt">The created at value.</param>
public sealed record BackupRecord(
    long Id,
    string DeviceId,
    string DeviceName,
    string InfName,
    string? DriverVersion,
    string BackupDirectory,
    DateTimeOffset CreatedAt);
