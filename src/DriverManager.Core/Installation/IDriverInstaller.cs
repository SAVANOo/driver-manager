using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Installation;

/// <summary>
/// Stages and installs driver .inf files or official runtime commands and handles backup rollback.
/// </summary>
public interface IDriverInstaller
{
    /// <summary>
    /// Executes the install inf operation asynchronously.
    /// </summary>
    Task<InstallExecutionResult> InstallInfAsync(string infPath, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the install command operation asynchronously.
    /// </summary>
    Task<InstallExecutionResult> InstallCommandAsync(string commandLine, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the rollback from backup operation asynchronously.
    /// </summary>
    Task<InstallExecutionResult> RollbackFromBackupAsync(BackupRecord backup, CancellationToken cancellationToken = default);
}
