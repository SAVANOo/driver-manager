using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

/// <summary>
/// Enumerates elevated operation kind values.
/// </summary>
public enum ElevatedOperationKind
{
    /// <summary>
    /// Represents the apply candidate value.
    /// </summary>
    ApplyCandidate,
    /// <summary>
    /// Represents the apply candidates value.
    /// </summary>
    ApplyCandidates,
    /// <summary>
    /// Represents the backup device value.
    /// </summary>
    BackupDevice,
    /// <summary>
    /// Represents the backup all value.
    /// </summary>
    BackupAll,
    /// <summary>
    /// Represents the create restore point value.
    /// </summary>
    CreateRestorePoint,
    /// <summary>
    /// Represents the rollback value.
    /// </summary>
    Rollback
}

/// <summary>
/// Pedido de operação de escrita que exige elevação. É serializado para um arquivo
/// temporário e executado por uma instância elevada do próprio executável.
/// </summary>
/// <param name="Kind">The kind value.</param>
/// <param name="DryRun">The dry run value.</param>
/// <param name="CreateRestorePoint">The create restore point value.</param>
/// <param name="CandidateJson">The candidate json value.</param>
/// <param name="CandidatesJson">The candidates json value.</param>
/// <param name="DeviceId">The device id value.</param>
/// <param name="HistoryId">The history id value.</param>
/// <param name="Description">The description value.</param>
/// <param name="CorrelationId">The correlation id value.</param>
/// <param name="ProgressPath">The progress path value.</param>
public sealed record ElevatedOperationRequest(
    ElevatedOperationKind Kind,
    bool DryRun = false,
    bool CreateRestorePoint = true,
    string? CandidateJson = null,
    string? CandidatesJson = null,
    string? DeviceId = null,
    long? HistoryId = null,
    string? Description = null,
    string? CorrelationId = null,
    string? ProgressPath = null);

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

/// <summary>
/// Represents the elevation json type.
/// </summary>
public static class ElevationJson
{
    /// <summary>
    /// Gets or sets the options.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Executes the serialize request operation.
    /// </summary>
    public static string SerializeRequest(ElevatedOperationRequest request) =>
        JsonSerializer.Serialize(request, Options);

    /// <summary>
    /// Executes the deserialize request operation.
    /// </summary>
    public static ElevatedOperationRequest? DeserializeRequest(string json) =>
        JsonSerializer.Deserialize<ElevatedOperationRequest>(json, Options);

    /// <summary>
    /// Executes the serialize result operation.
    /// </summary>
    public static string SerializeResult(ElevationResult result) =>
        JsonSerializer.Serialize(result, Options);

    /// <summary>
    /// Executes the deserialize result operation.
    /// </summary>
    public static ElevationResult? DeserializeResult(string json) =>
        JsonSerializer.Deserialize<ElevationResult>(json, Options);

    /// <summary>
    /// Executes the serialize progress operation.
    /// </summary>
    public static string SerializeProgress(InstallProgress progress) =>
        JsonSerializer.Serialize(progress, Options);

    /// <summary>
    /// Executes the deserialize progress operation.
    /// </summary>
    public static InstallProgress? DeserializeProgress(string json) =>
        JsonSerializer.Deserialize<InstallProgress>(json, Options);
}

/// <summary>
/// Interpreta os argumentos do processo elevado: <c>--elevated-run &lt;request&gt; &lt;result&gt;</c>.
/// </summary>
public static class ElevationArguments
{
    /// <summary>
    /// Holds the switch value.
    /// </summary>
    public const string Switch = "--elevated-run";

    /// <summary>
    /// Executes the try parse operation.
    /// </summary>
    public static bool TryParse(IReadOnlyList<string> args, out string requestPath, out string resultPath)
    {
        requestPath = string.Empty;
        resultPath = string.Empty;

        int index = -1;
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i].Equals(Switch, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || index + 2 >= args.Count)
        {
            return false;
        }

        requestPath = args[index + 1];
        resultPath = args[index + 2];
        return !string.IsNullOrWhiteSpace(requestPath) && !string.IsNullOrWhiteSpace(resultPath);
    }
}

/// <summary>
/// Executa operações de escrita que exigem privilégios elevados.
/// </summary>
public interface IElevatedOperationExecutor
{
    /// <summary>
    /// Executes the execute operation asynchronously.
    /// </summary>
    Task<ElevationResult> ExecuteAsync(ElevatedOperationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the execute operation asynchronously.
    /// </summary>
    Task<ElevationResult> ExecuteAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(request, cancellationToken);
}
