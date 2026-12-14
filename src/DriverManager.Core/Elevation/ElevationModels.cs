using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

public enum ElevatedOperationKind
{
    ApplyCandidate,
    ApplyCandidates,
    BackupDevice,
    BackupAll,
    CreateRestorePoint,
    Rollback
}

/// <summary>
/// Pedido de operação de escrita que exige elevação. É serializado para um arquivo
/// temporário e executado por uma instância elevada do próprio executável.
/// </summary>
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

public sealed record ElevationResult(
    bool Succeeded,
    bool RebootRequired,
    long? HistoryId,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None)
{
    public static ElevationResult Failure(ErrorCode errorCode, string message) =>
        new(false, false, null, message, errorCode);
}

public static class ElevationJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SerializeRequest(ElevatedOperationRequest request) =>
        JsonSerializer.Serialize(request, Options);

    public static ElevatedOperationRequest? DeserializeRequest(string json) =>
        JsonSerializer.Deserialize<ElevatedOperationRequest>(json, Options);

    public static string SerializeResult(ElevationResult result) =>
        JsonSerializer.Serialize(result, Options);

    public static ElevationResult? DeserializeResult(string json) =>
        JsonSerializer.Deserialize<ElevationResult>(json, Options);

    public static string SerializeProgress(InstallProgress progress) =>
        JsonSerializer.Serialize(progress, Options);

    public static InstallProgress? DeserializeProgress(string json) =>
        JsonSerializer.Deserialize<InstallProgress>(json, Options);
}

/// <summary>
/// Interpreta os argumentos do processo elevado: <c>--elevated-run &lt;request&gt; &lt;result&gt;</c>.
/// </summary>
public static class ElevationArguments
{
    public const string Switch = "--elevated-run";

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
    Task<ElevationResult> ExecuteAsync(ElevatedOperationRequest request, CancellationToken cancellationToken = default);

    Task<ElevationResult> ExecuteAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(request, cancellationToken);
}
