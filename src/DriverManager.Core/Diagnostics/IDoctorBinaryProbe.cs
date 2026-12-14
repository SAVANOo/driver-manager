namespace DriverManager.Core.Diagnostics;

/// <summary>Inspeciona o próprio executável em execução (hash SHA-256 e assinatura Authenticode).</summary>
public interface IDoctorBinaryProbe
{
    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    Task<DoctorBinaryResult> InspectAsync(CancellationToken cancellationToken = default);
}
