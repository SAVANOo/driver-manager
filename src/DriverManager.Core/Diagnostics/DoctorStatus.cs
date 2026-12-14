namespace DriverManager.Core.Diagnostics;

/// <summary>Status de uma checagem do comando <c>doctor</c>.</summary>
public enum DoctorStatus
{
    /// <summary>
    /// Represents the ok value.
    /// </summary>
    Ok,
    /// <summary>
    /// Represents the warning value.
    /// </summary>
    Warning,
    /// <summary>
    /// Represents the error value.
    /// </summary>
    Error
}
