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
