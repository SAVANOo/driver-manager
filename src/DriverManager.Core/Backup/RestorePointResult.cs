using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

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
