namespace DriverManager.Core.Models;

/// <summary>
/// Authenticode / catalog digital signature status of a file or package.
/// </summary>
public enum SignatureStatus
{
    Valid,
    Invalid,
    Unsigned,
    Unknown
}
