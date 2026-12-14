using DriverManager.Core.Models;

namespace DriverManager.Core.Persistence;

/// <summary>
/// Persists update history, ignored targets, driver backup records, and catalog cache entries.
/// </summary>
public interface IStateRepository
{
    /// <summary>
    /// Executes the initialize operation asynchronously.
    /// </summary>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the add history operation asynchronously.
    /// </summary>
    Task<long> AddHistoryAsync(UpdateHistoryEntry entry, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get history operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<UpdateHistoryEntry>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get history by id operation asynchronously.
    /// </summary>
    Task<UpdateHistoryEntry?> GetHistoryByIdAsync(long id, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the update history status operation asynchronously.
    /// </summary>
    Task UpdateHistoryStatusAsync(
        long id,
        OperationStatus status,
        bool rollbackAvailable,
        string? notes = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the add ignore operation asynchronously.
    /// </summary>
    Task AddIgnoreAsync(string targetKey, string? reason = null, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the remove ignore operation asynchronously.
    /// </summary>
    Task<bool> RemoveIgnoreAsync(string targetKey, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get ignored operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<IgnoredUpdate>> GetIgnoredAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the is ignored operation asynchronously.
    /// </summary>
    Task<bool> IsIgnoredAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the add backup operation asynchronously.
    /// </summary>
    Task<long> AddBackupAsync(BackupRecord record, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get backups operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<BackupRecord>> GetBackupsAsync(string? deviceId = null, int limit = 200, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get latest backup for device operation asynchronously.
    /// </summary>
    Task<BackupRecord?> GetLatestBackupForDeviceAsync(string deviceId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the delete backup operation asynchronously.
    /// </summary>
    Task<bool> DeleteBackupAsync(long id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Importa registros de histórico, ignorados e backups preservando ids e datas.
    /// </summary>
    Task ImportStateAsync(
        IReadOnlyList<UpdateHistoryEntry> history,
        IReadOnlyList<IgnoredUpdate> ignored,
        IReadOnlyList<BackupRecord> backups,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the set cache operation asynchronously.
    /// </summary>
    Task SetCacheAsync(CatalogCacheEntry entry, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the get valid cache operation asynchronously.
    /// </summary>
    Task<CatalogCacheEntry?> GetValidCacheAsync(string cacheKey, DateTimeOffset now, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the prune cache operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<string>> PruneCacheAsync(DateTimeOffset now, TimeSpan maxAge, CancellationToken cancellationToken = default);
    /// <summary>
    /// Executes the clear cache operation asynchronously.
    /// </summary>
    Task ClearCacheAsync(CancellationToken cancellationToken = default);
}
