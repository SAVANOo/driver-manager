using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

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
