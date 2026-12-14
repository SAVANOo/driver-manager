namespace DriverManager.Core.Privacy;

/// <summary>
/// Exporta e apaga dados pessoais locais do usuário (LGPD).
/// </summary>
public interface IPrivacyService
{
    Task<string> ExportAsync(string? outputPath = null, CancellationToken cancellationToken = default);

    Task<PrivacyEraseResult> EraseAsync(bool includeBackups, CancellationToken cancellationToken = default);
}
