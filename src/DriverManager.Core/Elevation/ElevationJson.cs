using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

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
