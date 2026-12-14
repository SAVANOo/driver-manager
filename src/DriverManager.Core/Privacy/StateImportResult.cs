namespace DriverManager.Core.Privacy;

/// <summary>
/// Resumo de um import de estado versionado (histórico, ignorados e backups).
/// </summary>
/// <param name="HistoryImported">Quantidade de registros de histórico importados.</param>
/// <param name="IgnoredImported">Quantidade de ignorados importados.</param>
/// <param name="BackupsImported">Quantidade de metadados de backup importados.</param>
public sealed record StateImportResult(
    int HistoryImported,
    int IgnoredImported,
    int BackupsImported);
