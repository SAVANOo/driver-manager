using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Installation;

/// <summary>
/// Represents the install execution result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="RebootRequired">The reboot required value.</param>
/// <param name="Output">The output value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the install execution result record.
/// </summary>
public sealed record InstallExecutionResult(
    bool Succeeded,
    bool RebootRequired,
    string Output,
    ErrorCode ErrorCode = ErrorCode.None);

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
