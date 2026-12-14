using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Enumerates restore point outcome values.
/// </summary>
public enum RestorePointOutcome
{
    /// <summary>
    /// Represents the created value.
    /// </summary>
    Created,
    /// <summary>
    /// Represents the skipped cooldown or disabled value.
    /// </summary>
    SkippedCooldownOrDisabled,
    /// <summary>
    /// Represents the failed value.
    /// </summary>
    Failed
}

/// <summary>
/// Represents the restore point result record.
/// </summary>
/// <param name="Outcome">The outcome value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the restore point result record.
/// </summary>
public sealed record RestorePointResult(
    RestorePointOutcome Outcome,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None);

/// <summary>
/// Creates Windows System Restore points prior to driver modifications.
/// </summary>
public interface IRestorePointService
{
    /// <summary>
    /// Executes the create restore point operation asynchronously.
    /// </summary>
    Task<RestorePointResult> CreateRestorePointAsync(
        string description,
        CancellationToken cancellationToken = default);
}
