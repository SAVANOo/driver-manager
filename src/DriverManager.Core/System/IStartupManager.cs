namespace DriverManager.Core.System;

/// <summary>
/// Manages automatic launch with Windows user logon.
/// </summary>
public interface IStartupManager
{
    bool IsEnabled();
    void SetEnabled(bool enabled, string? executablePath = null);
}
