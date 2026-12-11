namespace DriverManager.Core.Installation;

/// <summary>
/// Downloads and installs a driver update directly via Windows Update Agent (WUA COM).
/// </summary>
public interface IWuaInstaller
{
    Task<InstallExecutionResult> InstallByUpdateIdAsync(
        string updateId,
        CancellationToken cancellationToken = default);
}
