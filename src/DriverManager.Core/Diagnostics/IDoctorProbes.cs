namespace DriverManager.Core.Diagnostics;

/// <summary>Inspeciona o banco SQLite local sem modificar arquivos.</summary>
public interface IDoctorDatabaseProbe
{
    Task<DoctorDatabaseResult> InspectAsync(CancellationToken cancellationToken = default);
}

/// <summary>Verifica disponibilidade das fontes de interface/fallback.</summary>
public interface IDoctorFontProbe
{
    DoctorCheckResult Check();
}

/// <summary>Verifica conectividade de rede necessária para catálogos online.</summary>
public interface IDoctorNetworkProbe
{
    Task<DoctorCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}
