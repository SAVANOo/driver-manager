using System.IO;
using System.Diagnostics;
using System.Text.Json;
using DriverManager.Core.Installation;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Core.Elevation;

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
