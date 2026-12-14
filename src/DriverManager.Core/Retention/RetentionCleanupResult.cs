namespace DriverManager.Core.Retention;

/// <summary>
/// Resultado da limpeza de retenção com os itens removidos, backups preservados por rollback e erros.
/// </summary>
public sealed record RetentionCleanupResult(
    int ExpiredCacheEntriesRemoved,
    IReadOnlyList<string> RemovedCacheKeys,
    int ExpiredBackupsRemoved,
    IReadOnlyList<long> RemovedBackupIds,
    IReadOnlyList<long> PreservedRollbackBackupIds,
    int TemporaryDownloadEntriesRemoved,
    IReadOnlyList<string> RemovedTemporaryEntries,
    IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;

    public int TotalRemoved => ExpiredCacheEntriesRemoved + ExpiredBackupsRemoved + TemporaryDownloadEntriesRemoved;
}
