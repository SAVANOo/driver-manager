using DriverManager.Core.Composition;
using DriverManager.Core.Elevation;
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
                    result = await executor.ExecuteAsync(request, cancellationToken);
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
