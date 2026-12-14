using DriverManager.Core.Composition;
using DriverManager.Core.Elevation;
using DriverManager.Core.Installation;
using System.IO;
using System.Text;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;

namespace DriverManager.Desktop.Elevation;

/// <summary>
/// Host do processo elevado: lê o pedido, executa uma única operação e grava o
/// resultado (sempre), sem abrir janela.
/// </summary>
public static class ElevationHost
{
    public static async Task RunAsync(string requestPath, string resultPath, CancellationToken cancellationToken = default)
    {
        ElevationResult result;

        try
        {
            string json = await File.ReadAllTextAsync(requestPath, cancellationToken);
            ElevatedOperationRequest? request = ElevationJson.DeserializeRequest(json);

            if (request is null)
            {
                result = ElevationResult.Failure(ErrorCode.ElevationInvalidRequest, "Pedido elevado inválido.");
            }
            else
            {
                using AppServiceGraph services = AppServiceGraph.Create();
                try
                {
                    var executor = new ElevatedOperationExecutor(services);
                    var progress = string.IsNullOrWhiteSpace(request.ProgressPath)
                        ? null
                        : new FileProgressReporter(request.ProgressPath!);
                    result = await executor.ExecuteAsync(request, progress, cancellationToken);
                }
                finally
                {
                    services.HttpClient.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("elevation.fatal", "Falha na operação elevada.", ex);
            result = ElevationResult.Failure(
                ErrorCode.ElevationFailed,
                $"Falha inesperada na operação elevada ({ex.GetType().Name}). Consulte o log em '{FileAppLogger.GetDefaultDirectory()}'.");
        }

        await WriteResultAsync(resultPath, result, cancellationToken);
    }

    private sealed class FileProgressReporter(string path) : IProgress<InstallProgress>
    {
        private readonly object _gate = new();

        public void Report(InstallProgress value)
        {
            try
            {
                lock (_gate)
                {
                    File.AppendAllText(path, ElevationJson.SerializeProgress(value) + "\n");
                }
            }
            catch (IOException)
            {
                // Progresso é auxiliar; falhas de escrita não interrompem a operação.
            }
            catch (UnauthorizedAccessException)
            {
                // Idem.
            }
        }
    }

    private static async Task WriteResultAsync(
        string resultPath,
        ElevationResult result,
        CancellationToken cancellationToken)
    {
        string tempPath = resultPath + ".tmp";
        await File.WriteAllTextAsync(
            tempPath,
            ElevationJson.SerializeResult(result),
            Encoding.UTF8,
            cancellationToken);
        File.Move(tempPath, resultPath, overwrite: true);
    }
}
