namespace DriverManager.Core.Models;

/// <summary>
/// Represents the currently installed driver associated with a PnP device.
/// </summary>
/// <param name="DriverVersion">The driver version value.</param>
/// <param name="DriverDate">The driver date value.</param>
/// <param name="ProviderName">The provider name value.</param>
/// <param name="InfName">The inf name value.</param>
/// <param name="IsSigned">The is signed value.</param>
public sealed record InstalledDriver(
    string? DriverVersion,
    DateOnly? DriverDate,
    string? ProviderName,
    string? InfName,
    bool? IsSigned);
