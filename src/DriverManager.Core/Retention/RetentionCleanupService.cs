using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;

namespace DriverManager.Core.Retention;

/// <summary>
/// Remove cache expirado, downloads temporários antigos e backups além do máximo configurado.
/// Nunca remove backup referenciado por histórico com rollback disponível nem pastas fora da raiz gerenciada.
/// </summary>
public sealed class RetentionCleanupService : IRetentionCleanupService
{
    private readonly IStateRepository _repository;
    private readonly string _backupsRoot;
    private readonly string _downloadsRoot;
    private readonly TimeProvider _timeProvider;
    private readonly IAppLogger _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RetentionCleanupService"/>.
    /// </summary>
    public RetentionCleanupService(
        IStateRepository repository,
        string? backupsRoot = null,
        string? downloadsRoot = null,
        TimeProvider? timeProvider = null,
        IAppLogger? logger = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _backupsRoot = string.IsNullOrWhiteSpace(backupsRoot) ? GetDefaultBackupsRoot() : backupsRoot;
        _downloadsRoot = string.IsNullOrWhiteSpace(downloadsRoot) ? GetDefaultDownloadsRoot() : downloadsRoot;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    /// <summary>
    /// Executes the get default data root operation.
    /// </summary>
    public static string GetDefaultDataRoot()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "DriverManager");
    }

    /// <summary>
    /// Executes the get default backups root operation.
    /// </summary>
    public static string GetDefaultBackupsRoot() => Path.Combine(GetDefaultDataRoot(), "backups");

    /// <summary>
    /// Executes the get default downloads root operation.
    /// </summary>
    public static string GetDefaultDownloadsRoot() => Path.Combine(GetDefaultDataRoot(), "downloads");

    /// <summary>
    /// Executes the cleanup operation asynchronously.
    /// </summary>
    public async Task<RetentionCleanupResult> CleanupAsync(
        RetentionPolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        RetentionPolicy effective = policy.Normalize();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var errors = new List<string>();

        IReadOnlyList<string> removedCacheKeys = await _repository.PruneCacheAsync(
            now,
            TimeSpan.FromDays(effective.CacheRetentionDays),
            cancellationToken);

        (List<long> removedBackupIds, List<long> preservedRollbackIds) = await CleanupBackupsAsync(
            effective.MaxBackups,
            errors,
            cancellationToken);

        List<string> removedTemporaryEntries = CleanupTemporaryDownloads(
            effective.TemporaryDownloadRetentionDays,
            now,
            errors);

        var result = new RetentionCleanupResult(
            ExpiredCacheEntriesRemoved: removedCacheKeys.Count,
            RemovedCacheKeys: removedCacheKeys,
            ExpiredBackupsRemoved: removedBackupIds.Count,
            RemovedBackupIds: removedBackupIds,
            PreservedRollbackBackupIds: preservedRollbackIds,
            TemporaryDownloadEntriesRemoved: removedTemporaryEntries.Count,
            RemovedTemporaryEntries: removedTemporaryEntries,
            Errors: errors);

        LogCleanup(result);
        return result;
    }

    private async Task<(List<long> RemovedBackupIds, List<long> PreservedRollbackBackupIds)> CleanupBackupsAsync(
        int maxBackups,
        List<string> errors,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<BackupRecord> backups = await _repository.GetBackupsAsync(null, int.MaxValue, cancellationToken);
        IReadOnlyList<UpdateHistoryEntry> history = await _repository.GetHistoryAsync(int.MaxValue, cancellationToken);

        HashSet<string> rollbackProtectedDirectories = history
            .Where(static entry => entry.RollbackAvailable && !string.IsNullOrWhiteSpace(entry.BackupPath))
            .Select(static entry => NormalizePath(entry.BackupPath!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var removedIds = new List<long>();
        var preservedRollbackIds = new List<long>();

        for (int index = 0; index < backups.Count; index++)
        {
            BackupRecord backup = backups[index];
            if (index < maxBackups)
            {
                continue;
            }

            if (rollbackProtectedDirectories.Contains(NormalizePath(backup.BackupDirectory)))
            {
                preservedRollbackIds.Add(backup.Id);
                continue;
            }

            if (!IsManagedBackupDirectory(backup.BackupDirectory))
            {
                continue;
            }

            try
            {
                if (Directory.Exists(backup.BackupDirectory))
                {
                    Directory.Delete(backup.BackupDirectory, recursive: true);
                }

                if (await _repository.DeleteBackupAsync(backup.Id, cancellationToken))
                {
                    removedIds.Add(backup.Id);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(backup.BackupDirectory)}: {ex.Message}");
            }
        }

        return (removedIds, preservedRollbackIds);
    }

    private List<string> CleanupTemporaryDownloads(
        int retentionDays,
        DateTimeOffset now,
        List<string> errors)
    {
        var removedEntries = new List<string>();
        if (!Directory.Exists(_downloadsRoot))
        {
            return removedEntries;
        }

        DateTime cutoffUtc = (now - TimeSpan.FromDays(retentionDays)).UtcDateTime;
        foreach (string entry in Directory.EnumerateFileSystemEntries(_downloadsRoot))
        {
            bool isDirectory = Directory.Exists(entry);
            DateTime lastWriteUtc = isDirectory
                ? Directory.GetLastWriteTimeUtc(entry)
                : File.GetLastWriteTimeUtc(entry);

            if (lastWriteUtc >= cutoffUtc)
            {
                continue;
            }

            try
            {
                if (isDirectory)
                {
                    Directory.Delete(entry, recursive: true);
                }
                else
                {
                    File.Delete(entry);
                }

                removedEntries.Add(Path.GetFileName(entry));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(entry)}: {ex.Message}");
            }
        }

        return removedEntries;
    }

    private bool IsManagedBackupDirectory(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        try
        {
            string fullRoot = NormalizePath(_backupsRoot);
            string fullDirectory = NormalizePath(directory);
            string prefix = fullRoot + Path.DirectorySeparatorChar;
            return fullDirectory.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static string NormalizePath(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    private void LogCleanup(RetentionCleanupResult result)
    {
        var data = new Dictionary<string, object?>
        {
            ["expiredCacheEntriesRemoved"] = result.ExpiredCacheEntriesRemoved,
            ["removedCacheKeys"] = result.RemovedCacheKeys,
            ["expiredBackupsRemoved"] = result.ExpiredBackupsRemoved,
            ["removedBackupIds"] = result.RemovedBackupIds,
            ["preservedRollbackBackupIds"] = result.PreservedRollbackBackupIds,
            ["temporaryDownloadEntriesRemoved"] = result.TemporaryDownloadEntriesRemoved,
            ["removedTemporaryEntries"] = result.RemovedTemporaryEntries,
            ["errorCount"] = result.Errors.Count
        };

        OperationAudit.Record(
            "retention.cleanup",
            result.Succeeded ? "success" : "partial",
            data);

        _logger.Log(
            result.Succeeded ? LogLevel.Information : LogLevel.Warning,
            "retention.cleanup",
            "Limpeza de retencao concluida.",
            data);
    }
}
