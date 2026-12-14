using DriverManager.Core.Backup;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Core.Installation;

/// <summary>
/// Represents the orchestration result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="RebootRequired">The reboot required value.</param>
/// <param name="HistoryId">The history id value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the orchestration result record.
/// </summary>
public sealed record OrchestrationResult(
    bool Succeeded,
    bool RebootRequired,
    long? HistoryId,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None);
