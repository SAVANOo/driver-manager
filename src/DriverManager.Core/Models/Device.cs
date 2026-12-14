namespace DriverManager.Core.Models;

/// <summary>
/// Represents a Windows Plug and Play hardware device.
/// </summary>
/// <param name="DeviceId">The device id value.</param>
/// <param name="Name">The name value.</param>
/// <param name="Manufacturer">The manufacturer value.</param>
/// <param name="DeviceClass">The device class value.</param>
/// <param name="HardwareIds">The hardware ids value.</param>
/// <param name="CompatibleIds">The compatible ids value.</param>
/// <param name="Status">The status value.</param>
/// <param name="ConfigManagerErrorCode">The config manager error code value.</param>
public sealed record Device(
    string DeviceId,
    string Name,
    string? Manufacturer,
    string? DeviceClass,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds,
    DeviceStatus Status,
    uint? ConfigManagerErrorCode);
