namespace DriverManager.Core.Retention;

/// <summary>
/// Resultado da limpeza de retenção com os itens removidos, backups preservados por rollback e erros.
/// </summary>
/// <param name="ExpiredCacheEntriesRemoved">The expired cache entries removed value.</param>
/// <param name="RemovedCacheKeys">The removed cache keys value.</param>
/// <param name="ExpiredBackupsRemoved">The expired backups removed value.</param>
/// <param name="RemovedBackupIds">The removed backup ids value.</param>
/// <param name="PreservedRollbackBackupIds">The preserved rollback backup ids value.</param>
/// <param name="TemporaryDownloadEntriesRemoved">The temporary download entries removed value.</param>
/// <param name="RemovedTemporaryEntries">The removed temporary entries value.</param>
/// <param name="Errors">The errors value.</param>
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
    /// <summary>
    /// Gets or sets the succeeded.
    /// </summary>
    public bool Succeeded => Errors.Count == 0;

    /// <summary>
    /// Gets or sets the total removed.
    /// </summary>
    public int TotalRemoved => ExpiredCacheEntriesRemoved + ExpiredBackupsRemoved + TemporaryDownloadEntriesRemoved;
}
