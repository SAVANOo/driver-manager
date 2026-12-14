namespace DriverManager.Core.Hardware;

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
