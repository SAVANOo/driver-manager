namespace DriverManager.Core.Models;

/// <summary>
/// Represents the currently installed driver associated with a PnP device.
/// </summary>
public sealed record InstalledDriver(
    string? DriverVersion,
    DateOnly? DriverDate,
    string? ProviderName,
    string? InfName,
    bool? IsSigned);
