using System.Diagnostics;
using System.Text;

namespace DriverManager.Core.System;

/// <summary>
/// Executes external Windows processes with redirected stdout/stderr and cancellation support.
/// </summary>
public sealed class SystemProcessRunner : IProcessRunner
{
    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    public async Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            }
        };

        process.Start();

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout.HasValue)
        {
            linkedCts.CancelAfter(timeout.Value);
        }

        try
        {
            await process.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Ignore cleanup failure when killing process.
            }

            throw;
        }

        string stdout = await stdoutTask;
        string stderr = await stderrTask;

        return new ProcessExecutionResult(process.ExitCode, stdout, stderr);
    }
}
