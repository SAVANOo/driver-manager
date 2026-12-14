using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;

namespace DriverManager.Core.Elevation;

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
