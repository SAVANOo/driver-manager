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

/// <summary>
/// Raw signed driver projection from Windows WMI/SetupAPI.
/// </summary>
/// <param name="DeviceId">The device id value.</param>
/// <param name="DriverVersion">The driver version value.</param>
/// <param name="RawDriverDate">The raw driver date value.</param>
/// <param name="DriverProviderName">The driver provider name value.</param>
/// <param name="InfName">The inf name value.</param>
/// <param name="IsSigned">The is signed value.</param>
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
    /// <summary>
    /// Executes the read entities operation.
    /// </summary>
    IReadOnlyList<RawPnpEntity> ReadEntities();
    /// <summary>
    /// Executes the read signed drivers operation.
    /// </summary>
    IReadOnlyList<RawSignedDriver> ReadSignedDrivers();
}
