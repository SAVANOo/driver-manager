using System.IO;
using System.Diagnostics;
using System.Text.Json;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Core.Elevation;

/// <summary>
/// Inicia um processo elevado e aguarda sua conclusão. Abstraído para permitir
/// testar o fluxo de elevação sem disparar UAC.
/// </summary>
public interface IElevatedProcessLauncher
{
    int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout);
}

public sealed class ShellElevatedProcessLauncher : IElevatedProcessLauncher
{
    public int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout)
    {
        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Não foi possível iniciar o processo elevado.");

        if (!process.WaitForExit(timeout))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Processo já encerrou.
            }

            throw new TimeoutException($"A operação elevada excedeu {timeout.TotalMinutes:F0} minutos.");
        }

        return process.ExitCode;
    }
}

/// <summary>
/// Executa operações de escrita com o menor privilégio possível: quando o app não é
/// Administrador, a operação é delegada a uma instância elevada do próprio executável
/// (<c>--elevated-run</c>), que grava o resultado em arquivo temporário.
/// </summary>
public sealed class ElevatedOperationRunner
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromMinutes(30);

    private readonly IElevatedOperationExecutor _executor;
    private readonly IPrivilegeChecker _privilegeChecker;
    private readonly IElevatedProcessLauncher _launcher;

    public ElevatedOperationRunner(
        IElevatedOperationExecutor executor,
        IPrivilegeChecker privilegeChecker,
        IElevatedProcessLauncher? launcher = null)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _privilegeChecker = privilegeChecker ?? throw new ArgumentNullException(nameof(privilegeChecker));
        _launcher = launcher ?? new ShellElevatedProcessLauncher();
    }

    public async Task<ElevationResult> RunAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_privilegeChecker.IsAdministrator())
        {
            return await _executor.ExecuteAsync(request, cancellationToken);
        }

        return await RunElevatedAsync(request, cancellationToken);
    }

    private async Task<ElevationResult> RunElevatedAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken)
    {
        string? executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return ElevationResult.Failure(ErrorCode.ElevationExecutableNotFound, "Não foi possível localizar o executável para elevação.");
        }

        request = request with
        {
            CorrelationId = request.CorrelationId ?? OperationAudit.CorrelationId ?? OperationAudit.BeginCorrelation()
        };

        string workDirectory = Path.Combine(
            Path.GetTempPath(),
            "DriverManager",
            "elevation",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);

        string requestPath = Path.Combine(workDirectory, "request.json");
        string resultPath = Path.Combine(workDirectory, "result.json");

        try
        {
            await File.WriteAllTextAsync(requestPath, ElevationJson.SerializeRequest(request), cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = $"{ElevationArguments.Switch} \"{requestPath}\" \"{resultPath}\"",
                UseShellExecute = true,
                Verb = "runas"
            };

            int exitCode;
            try
            {
                exitCode = _launcher.RunElevatedAndWait(startInfo, OperationTimeout);
            }
            catch (global::System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                AppLog.Warn("elevation.cancelled", "Elevação cancelada pelo usuário.");
                return ElevationResult.Failure(ErrorCode.ElevationCancelled, "Operação cancelada: a elevação (UAC) não foi autorizada.");
            }

            if (!File.Exists(resultPath))
            {
                AppLog.Error("elevation.noresult", "Processo elevado encerrou sem gravar resultado.", data: new Dictionary<string, object?> { ["exitCode"] = exitCode });
                return ElevationResult.Failure(ErrorCode.ElevationNoResult, "A operação elevada não retornou resultado. Consulte o log para detalhes.");
            }

            string json = await File.ReadAllTextAsync(resultPath, cancellationToken);
            ElevationResult? result = ElevationJson.DeserializeResult(json);
            return result ?? ElevationResult.Failure(ErrorCode.ElevationInvalidResult, "Resultado da operação elevada inválido.");
        }
        finally
        {
            TryDeleteDirectory(workDirectory);
        }
    }

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // Arquivos temporários serão limpos pelo sistema.
        }
        catch (UnauthorizedAccessException)
        {
            // Idem.
        }
    }
}
