namespace DriverManager.Core.Models;

/// <summary>
/// Operational status of a Plug and Play device mapped from Windows Configuration Manager error codes.
/// </summary>
public enum DeviceStatus
{
    Ok,
    MissingDriver,
    Faulty,
    Disabled,
    Disconnected
}
