using DriverManager.Core.Models;
using DriverManager.Core.Results;

namespace DriverManager.Core.Backup;

/// <summary>
/// Represents the backup execution result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="CreatedBackups">The created backups value.</param>
/// <param name="RestorePointResult">The restore point result value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the backup execution result record.
/// </summary>
public sealed record BackupExecutionResult(
    bool Succeeded,
    IReadOnlyList<BackupRecord> CreatedBackups,
    RestorePointResult? RestorePointResult,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None);
