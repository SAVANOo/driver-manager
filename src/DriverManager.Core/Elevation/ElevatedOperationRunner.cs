using System.IO;
using System.Diagnostics;
using System.Text.Json;
using DriverManager.Core.Installation;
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
    /// <summary>
    /// Executes the run elevated and wait operation.
    /// </summary>
    int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout);

    /// <summary>
    /// Executes the run elevated and wait operation.
    /// </summary>
    int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout, CancellationToken cancellationToken) =>
        RunElevatedAndWait(startInfo, timeout);
}

/// <summary>
/// Represents the shell elevated process launcher type.
/// </summary>
public sealed class ShellElevatedProcessLauncher : IElevatedProcessLauncher
{
    /// <summary>
    /// Executes the run elevated and wait operation.
    /// </summary>
    public int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout) =>
        RunElevatedAndWait(startInfo, timeout, CancellationToken.None);

    /// <summary>
    /// Executes the run elevated and wait operation.
    /// </summary>
    public int RunElevatedAndWait(ProcessStartInfo startInfo, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Não foi possível iniciar o processo elevado.");

        DateTime deadline = DateTime.UtcNow + timeout;
        while (!process.WaitForExit(200))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                KillProcessTree(process);
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (DateTime.UtcNow >= deadline)
            {
                KillProcessTree(process);
                throw new TimeoutException($"A operação elevada excedeu {timeout.TotalMinutes:F0} minutos.");
            }
        }

        return process.ExitCode;
    }

    private static void KillProcessTree(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Processo já encerrou.
        }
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

    /// <summary>
    /// Initializes a new instance of <see cref="ElevatedOperationRunner"/>.
    /// </summary>
    public ElevatedOperationRunner(
        IElevatedOperationExecutor executor,
        IPrivilegeChecker privilegeChecker,
        IElevatedProcessLauncher? launcher = null)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _privilegeChecker = privilegeChecker ?? throw new ArgumentNullException(nameof(privilegeChecker));
        _launcher = launcher ?? new ShellElevatedProcessLauncher();
    }

    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    public async Task<ElevationResult> RunAsync(
        ElevatedOperationRequest request,
        IProgress<InstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (_privilegeChecker.IsAdministrator())
        {
            return await _executor.ExecuteAsync(request, progress, cancellationToken);
        }

        return await RunElevatedAsync(request, cancellationToken, progress);
    }

    private async Task<ElevationResult> RunElevatedAsync(
        ElevatedOperationRequest request,
        CancellationToken cancellationToken,
        IProgress<InstallProgress>? progress)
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
        string progressPath = Path.Combine(workDirectory, "progress.jsonl");

        try
        {
            request = request with { ProgressPath = progressPath };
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
                Task<int> processTask = Task.Run(
                    () => _launcher.RunElevatedAndWait(startInfo, OperationTimeout, cancellationToken),
                    cancellationToken);
                exitCode = await AwaitProcessWithProgressAsync(processTask, progressPath, progress, cancellationToken);
            }
            catch (global::System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                AppLog.Warn("elevation.cancelled", "Elevação cancelada pelo usuário.");
                return ElevationResult.Failure(ErrorCode.ElevationCancelled, "Operação cancelada: a elevação (UAC) não foi autorizada.");
            }
            catch (OperationCanceledException)
            {
                AppLog.Warn("elevation.cancelled", "Operação elevada cancelada pelo usuário.");
                throw;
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

    private static async Task<int> AwaitProcessWithProgressAsync(
        Task<int> processTask,
        string progressPath,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        int reportedLines = 0;
        while (!processTask.IsCompleted)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (progress is not null)
            {
                ReportNewProgressLines(progressPath, progress, ref reportedLines);
            }

            Task delay = Task.Delay(200, cancellationToken);
            Task finished = await Task.WhenAny(processTask, delay);
            if (finished == delay)
            {
                continue;
            }

            break;
        }

        if (progress is not null)
        {
            ReportNewProgressLines(progressPath, progress, ref reportedLines);
        }

        return await processTask;
    }

    private static void ReportNewProgressLines(
        string progressPath,
        IProgress<InstallProgress> progress,
        ref int reportedLines)
    {
        if (!File.Exists(progressPath))
        {
            return;
        }

        string[] lines;
        try
        {
            lines = File.ReadAllLines(progressPath);
        }
        catch (IOException)
        {
            return;
        }

        for (int i = reportedLines; i < lines.Length; i++)
        {
            InstallProgress? item = ElevationJson.DeserializeProgress(lines[i]);
            if (item is not null)
            {
                progress.Report(item);
            }
        }

        reportedLines = lines.Length;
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
