namespace DriverManager.Core.Models;

/// <summary>
/// Authenticode / catalog digital signature status of a file or package.
/// </summary>
public enum SignatureStatus
{
    /// <summary>
    /// Represents the valid value.
    /// </summary>
    Valid,
    /// <summary>
    /// Represents the invalid value.
    /// </summary>
    Invalid,
    /// <summary>
    /// Represents the unsigned value.
    /// </summary>
    Unsigned,
    /// <summary>
    /// Represents the unknown value.
    /// </summary>
    Unknown
}
