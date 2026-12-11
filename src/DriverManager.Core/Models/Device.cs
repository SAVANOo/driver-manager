namespace DriverManager.Core.Models;

/// <summary>
/// Represents a Windows Plug and Play hardware device.
/// </summary>
public sealed record Device(
    string DeviceId,
    string Name,
    string? Manufacturer,
    string? DeviceClass,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds,
    DeviceStatus Status,
    uint? ConfigManagerErrorCode);
