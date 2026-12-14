using DriverManager.Core.Models;

namespace DriverManager.Core.Persistence;

/// <summary>
/// Persists update history, ignored targets, driver backup records, and catalog cache entries.
/// </summary>
public interface IStateRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<long> AddHistoryAsync(UpdateHistoryEntry entry, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UpdateHistoryEntry>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task<UpdateHistoryEntry?> GetHistoryByIdAsync(long id, CancellationToken cancellationToken = default);
    Task UpdateHistoryStatusAsync(
        long id,
        OperationStatus status,
        bool rollbackAvailable,
        string? notes = null,
        CancellationToken cancellationToken = default);

    Task AddIgnoreAsync(string targetKey, string? reason = null, CancellationToken cancellationToken = default);
    Task<bool> RemoveIgnoreAsync(string targetKey, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IgnoredUpdate>> GetIgnoredAsync(CancellationToken cancellationToken = default);
    Task<bool> IsIgnoredAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default);

    Task<long> AddBackupAsync(BackupRecord record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BackupRecord>> GetBackupsAsync(string? deviceId = null, int limit = 200, CancellationToken cancellationToken = default);
    Task<BackupRecord?> GetLatestBackupForDeviceAsync(string deviceId, CancellationToken cancellationToken = default);
    Task<bool> DeleteBackupAsync(long id, CancellationToken cancellationToken = default);

    Task SetCacheAsync(CatalogCacheEntry entry, CancellationToken cancellationToken = default);
    Task<CatalogCacheEntry?> GetValidCacheAsync(string cacheKey, DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> PruneCacheAsync(DateTimeOffset now, TimeSpan maxAge, CancellationToken cancellationToken = default);
    Task ClearCacheAsync(CancellationToken cancellationToken = default);
}
