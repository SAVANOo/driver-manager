namespace DriverManager.Core.Diagnostics;

/// <summary>Inspeciona o banco SQLite local sem modificar arquivos.</summary>
public interface IDoctorDatabaseProbe
{
    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    Task<DoctorDatabaseResult> InspectAsync(CancellationToken cancellationToken = default);
}
