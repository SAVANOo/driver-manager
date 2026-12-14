namespace DriverManager.Core.Installation;

/// <summary>
/// Downloads and installs a driver update directly via Windows Update Agent (WUA COM).
/// </summary>
public interface IWuaInstaller
{
    /// <summary>
    /// Executes the install by update id operation asynchronously.
    /// </summary>
    Task<InstallExecutionResult> InstallByUpdateIdAsync(
        string updateId,
        CancellationToken cancellationToken = default);
}
