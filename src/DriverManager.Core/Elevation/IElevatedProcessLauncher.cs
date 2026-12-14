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
