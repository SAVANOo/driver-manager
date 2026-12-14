namespace DriverManager.Core.Privacy;

/// <summary>
/// Resultado objetivo de uma operação de exclusão de dados pessoais.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="DatabaseFilesRemoved">The database files removed value.</param>
/// <param name="LogFilesRemoved">The log files removed value.</param>
/// <param name="BackupDirectoriesRemoved">The backup directories removed value.</param>
/// <param name="Errors">The errors value.</param>
public sealed record PrivacyEraseResult(
    bool Succeeded,
    int DatabaseFilesRemoved,
    int LogFilesRemoved,
    int BackupDirectoriesRemoved,
    IReadOnlyList<string> Errors);
