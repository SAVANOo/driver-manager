namespace DriverManager.Core.Diagnostics;

/// <summary>Inspeciona o banco SQLite local sem modificar arquivos.</summary>
public interface IDoctorDatabaseProbe
{
    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    Task<DoctorDatabaseResult> InspectAsync(CancellationToken cancellationToken = default);
}

/// <summary>Verifica disponibilidade das fontes de interface/fallback.</summary>
public interface IDoctorFontProbe
{
    /// <summary>
    /// Executes the check operation.
    /// </summary>
    DoctorCheckResult Check();
}

/// <summary>Verifica conectividade de rede necessária para catálogos online.</summary>
public interface IDoctorNetworkProbe
{
    /// <summary>
    /// Executes the check operation asynchronously.
    /// </summary>
    Task<DoctorCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}

/// <summary>Inspeciona o próprio executável em execução (hash SHA-256 e assinatura Authenticode).</summary>
public interface IDoctorBinaryProbe
{
    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    Task<DoctorBinaryResult> InspectAsync(CancellationToken cancellationToken = default);
}
