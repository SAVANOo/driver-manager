using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

/// <summary>
/// Represents the elevation result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="RebootRequired">The reboot required value.</param>
/// <param name="HistoryId">The history id value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the elevation result record.
/// </summary>
public sealed record ElevationResult(
    bool Succeeded,
    bool RebootRequired,
    long? HistoryId,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None)
{
    /// <summary>
    /// Executes the failure operation.
    /// </summary>
    public static ElevationResult Failure(ErrorCode errorCode, string message) =>
        new(false, false, null, message, errorCode);
}
