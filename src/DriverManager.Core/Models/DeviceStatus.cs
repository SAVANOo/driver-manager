namespace DriverManager.Core.Models;

/// <summary>
/// Operational status of a Plug and Play device mapped from Windows Configuration Manager error codes.
/// </summary>
public enum DeviceStatus
{
    /// <summary>
    /// Represents the ok value.
    /// </summary>
    Ok,
    /// <summary>
    /// Represents the missing driver value.
    /// </summary>
    MissingDriver,
    /// <summary>
    /// Represents the faulty value.
    /// </summary>
    Faulty,
    /// <summary>
    /// Represents the disabled value.
    /// </summary>
    Disabled,
    /// <summary>
    /// Represents the disconnected value.
    /// </summary>
    Disconnected
}
