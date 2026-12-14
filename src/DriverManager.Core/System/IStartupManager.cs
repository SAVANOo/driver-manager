namespace DriverManager.Core.System;

/// <summary>
/// Manages automatic launch with Windows user logon.
/// </summary>
public interface IStartupManager
{
    /// <summary>
    /// Executes the is enabled operation.
    /// </summary>
    bool IsEnabled();
    /// <summary>
    /// Executes the set enabled operation.
    /// </summary>
    void SetEnabled(bool enabled, string? executablePath = null);
}
