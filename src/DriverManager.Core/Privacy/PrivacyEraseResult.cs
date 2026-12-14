namespace DriverManager.Core.Privacy;

/// <summary>
/// Resultado objetivo de uma operação de exclusão de dados pessoais.
/// </summary>
public sealed record PrivacyEraseResult(
    bool Succeeded,
    int DatabaseFilesRemoved,
    int LogFilesRemoved,
    int BackupDirectoriesRemoved,
    IReadOnlyList<string> Errors);
