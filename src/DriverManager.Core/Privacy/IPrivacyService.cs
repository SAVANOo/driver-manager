namespace DriverManager.Core.Privacy;

/// <summary>
/// Exporta e apaga dados pessoais locais do usuário (LGPD).
/// </summary>
public interface IPrivacyService
{
    /// <summary>
    /// Executes the export operation asynchronously.
    /// </summary>
    Task<string> ExportAsync(string? outputPath = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Importa um arquivo de estado versionado previamente exportado.
    /// </summary>
    Task<StateImportResult> ImportAsync(string inputPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the erase operation asynchronously.
    /// </summary>
    Task<PrivacyEraseResult> EraseAsync(bool includeBackups, CancellationToken cancellationToken = default);
}
