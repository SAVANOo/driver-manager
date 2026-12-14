namespace DriverManager.Core.Hardware;

/// <summary>
/// Raw PnP entity projection from Windows WMI/SetupAPI.
/// </summary>
/// <param name="DeviceId">The device id value.</param>
/// <param name="Name">The name value.</param>
/// <param name="Manufacturer">The manufacturer value.</param>
/// <param name="PnpClass">The pnp class value.</param>
/// <param name="ConfigManagerErrorCode">The config manager error code value.</param>
/// <param name="HardwareIds">The hardware ids value.</param>
/// <param name="CompatibleIds">The compatible ids value.</param>
public sealed record RawPnpEntity(
    string DeviceId,
    string? Name,
    string? Manufacturer,
    string? PnpClass,
    uint? ConfigManagerErrorCode,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds);
