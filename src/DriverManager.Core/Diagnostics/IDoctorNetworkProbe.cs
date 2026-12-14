namespace DriverManager.Core.Diagnostics;

/// <summary>Verifica conectividade de rede necessária para catálogos online.</summary>
public interface IDoctorNetworkProbe
{
    /// <summary>
    /// Executes the check operation asynchronously.
    /// </summary>
    Task<DoctorCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}
