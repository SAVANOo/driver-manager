using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Installation;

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
    Task<InstallExecutionResult> InstallInfAsync(string infPath, CancellationToken cancellationToken = default);
    Task<InstallExecutionResult> InstallCommandAsync(string commandLine, CancellationToken cancellationToken = default);
    Task<InstallExecutionResult> RollbackFromBackupAsync(BackupRecord backup, CancellationToken cancellationToken = default);
}
