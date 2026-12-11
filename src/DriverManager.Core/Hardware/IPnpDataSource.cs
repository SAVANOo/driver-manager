namespace DriverManager.Core.Hardware;

/// <summary>
/// Raw PnP entity projection from Windows WMI/SetupAPI.
/// </summary>
public sealed record RawPnpEntity(
    string DeviceId,
    string? Name,
    string? Manufacturer,
    string? PnpClass,
    uint? ConfigManagerErrorCode,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds);

/// <summary>
/// Raw signed driver projection from Windows WMI/SetupAPI.
/// </summary>
public sealed record RawSignedDriver(
    string DeviceId,
    string? DriverVersion,
    string? RawDriverDate,
    string? DriverProviderName,
    string? InfName,
    bool? IsSigned);

/// <summary>
/// Abstraction over the underlying Windows PnP data source to allow deterministic unit testing.
/// </summary>
public interface IPnpDataSource
{
    IReadOnlyList<RawPnpEntity> ReadEntities();
    IReadOnlyList<RawSignedDriver> ReadSignedDrivers();
}
