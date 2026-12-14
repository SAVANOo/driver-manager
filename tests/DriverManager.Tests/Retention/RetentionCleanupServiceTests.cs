using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Retention;

namespace DriverManager.Tests.Retention;

public sealed class RetentionCleanupServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"dm-retention-{Guid.NewGuid():N}");
    private readonly string _backupsRoot;
    private readonly string _downloadsRoot;
    private readonly SqliteStateRepository _repository;

    public RetentionCleanupServiceTests()
    {
        Directory.CreateDirectory(_tempRoot);
        _backupsRoot = Path.Combine(_tempRoot, "backups");
        _downloadsRoot = Path.Combine(_tempRoot, "downloads");
        Directory.CreateDirectory(_backupsRoot);
        Directory.CreateDirectory(_downloadsRoot);
        _repository = new SqliteStateRepository(Path.Combine(_tempRoot, "state.db"));
    }

    [Fact]
    public async Task Cleanup_AppliesRetentionPolicy_RemovesOldItemsAndLogsWhatWasRemoved()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await _repository.SetCacheAsync(new CatalogCacheEntry(
            "cache:expired", "Catalog", "[]", now.AddHours(-2), now.AddHours(-1)));
        await _repository.SetCacheAsync(new CatalogCacheEntry(
            "cache:old", "Catalog", "[]", now.AddDays(-40), now.AddDays(30)));
        await _repository.SetCacheAsync(new CatalogCacheEntry(
            "cache:fresh", "Catalog", "[]", now, now.AddDays(1)));

        long backup1 = await AddBackupWithDirectoryAsync("oem1.inf", now.AddDays(-40));
        long backup2 = await AddBackupWithDirectoryAsync("oem2.inf", now.AddDays(-30));
        long backup3 = await AddBackupWithDirectoryAsync("oem3.inf", now.AddDays(-2));
        long backup4 = await AddBackupWithDirectoryAsync("oem4.inf", now.AddHours(-1));

        string oldDownloadDir = Path.Combine(_downloadsRoot, "old-download");
        string oldDownloadFile = Path.Combine(_downloadsRoot, "old-package.cab");
        string freshDownloadDir = Path.Combine(_downloadsRoot, "fresh-download");
        string freshDownloadFile = Path.Combine(_downloadsRoot, "fresh-package.cab");
        Directory.CreateDirectory(oldDownloadDir);
        File.WriteAllText(Path.Combine(oldDownloadDir, "pkg.inf"), "[Version]");
        File.WriteAllText(oldDownloadFile, "old");
        Directory.CreateDirectory(freshDownloadDir);
        File.WriteAllText(freshDownloadFile, "fresh");
        DateTime oldTime = now.AddDays(-40).UtcDateTime;
        Directory.SetLastWriteTimeUtc(oldDownloadDir, oldTime);
        File.SetLastWriteTimeUtc(oldDownloadFile, oldTime);

        var audit = new RecordingAuditLogger();
        IOperationAuditLogger previous = OperationAudit.Current;
        OperationAudit.Current = audit;
        try
        {
            var service = new RetentionCleanupService(_repository, _backupsRoot, _downloadsRoot);
            RetentionCleanupResult result = await service.CleanupAsync(new RetentionPolicy(
                CacheRetentionDays: 30,
                TemporaryDownloadRetentionDays: 30,
                MaxBackups: 2));

            Assert.True(result.Succeeded, string.Join("; ", result.Errors));
            Assert.Equal(2, result.ExpiredCacheEntriesRemoved);
            Assert.Contains("cache:expired", result.RemovedCacheKeys);
            Assert.Contains("cache:old", result.RemovedCacheKeys);
            Assert.Null(await _repository.GetValidCacheAsync("cache:expired", now));
            Assert.NotNull(await _repository.GetValidCacheAsync("cache:fresh", now));

            Assert.Equal(2, result.ExpiredBackupsRemoved);
            Assert.Contains(backup1, result.RemovedBackupIds);
            Assert.Contains(backup2, result.RemovedBackupIds);
            Assert.DoesNotContain(backup3, result.RemovedBackupIds);
            Assert.DoesNotContain(backup4, result.RemovedBackupIds);
            IReadOnlyList<BackupRecord> remaining = await _repository.GetBackupsAsync(null, int.MaxValue);
            Assert.Equal(2, remaining.Count);
            Assert.DoesNotContain(remaining, b => b.Id == backup1 || b.Id == backup2);

            Assert.Equal(2, result.TemporaryDownloadEntriesRemoved);
            Assert.Contains("old-download", result.RemovedTemporaryEntries);
            Assert.Contains("old-package.cab", result.RemovedTemporaryEntries);
            Assert.False(Directory.Exists(oldDownloadDir));
            Assert.False(File.Exists(oldDownloadFile));
            Assert.True(Directory.Exists(freshDownloadDir));
            Assert.True(File.Exists(freshDownloadFile));

            OperationAuditEntry entry = Assert.Single(audit.Entries, e => e.Operation == "retention.cleanup");
            Assert.Equal("success", entry.Result);
            Assert.Equal(2, entry.Data!["expiredCacheEntriesRemoved"]);
            Assert.Equal(2, entry.Data["expiredBackupsRemoved"]);
            Assert.Equal(2, entry.Data["temporaryDownloadEntriesRemoved"]);
            Assert.Contains("cache:expired", Assert.IsAssignableFrom<IEnumerable<string>>(entry.Data["removedCacheKeys"]));
            Assert.Contains(backup1, Assert.IsAssignableFrom<IEnumerable<long>>(entry.Data["removedBackupIds"]));
            Assert.Contains("old-download", Assert.IsAssignableFrom<IEnumerable<string>>(entry.Data["removedTemporaryEntries"]));
        }
        finally
        {
            OperationAudit.Current = previous;
        }
    }

    [Fact]
    public async Task Cleanup_DoesNotRemoveBackupWithAvailableRollback()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        long protectedBackupId = await AddBackupWithDirectoryAsync("protected.inf", now.AddDays(-90));
        long removableBackupId = await AddBackupWithDirectoryAsync("old.inf", now.AddDays(-60));
        long newestBackupId = await AddBackupWithDirectoryAsync("new.inf", now.AddHours(-1));

        IReadOnlyList<BackupRecord> before = await _repository.GetBackupsAsync(null, int.MaxValue);
        BackupRecord protectedBackup = Assert.Single(before, b => b.Id == protectedBackupId);
        await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            Id: 0,
            DeviceId: "DEV-1",
            DeviceName: "GPU",
            PreviousVersion: "1.0",
            NewVersion: "2.0",
            BackupPath: protectedBackup.BackupDirectory,
            OperationDate: now.AddDays(-90),
            Status: OperationStatus.Success,
            RollbackAvailable: true,
            Notes: null));

        var service = new RetentionCleanupService(_repository, _backupsRoot, _downloadsRoot);
        RetentionCleanupResult result = await service.CleanupAsync(new RetentionPolicy(
            CacheRetentionDays: 30,
            TemporaryDownloadRetentionDays: 30,
            MaxBackups: 1));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal([removableBackupId], result.RemovedBackupIds);
        Assert.Contains(protectedBackupId, result.PreservedRollbackBackupIds);
        Assert.True(Directory.Exists(protectedBackup.BackupDirectory));

        IReadOnlyList<BackupRecord> remaining = await _repository.GetBackupsAsync(null, int.MaxValue);
        Assert.Equal(2, remaining.Count);
        Assert.Contains(remaining, b => b.Id == protectedBackupId);
        Assert.Contains(remaining, b => b.Id == newestBackupId);
        Assert.DoesNotContain(remaining, b => b.Id == removableBackupId);
    }

    private async Task<long> AddBackupWithDirectoryAsync(string infName, DateTimeOffset createdAt)
    {
        string directory = Path.Combine(_backupsRoot, $"{createdAt:yyyyMMddHHmmss}_{Path.GetFileNameWithoutExtension(infName)}");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, infName), "[Version]");
        return await _repository.AddBackupAsync(new BackupRecord(
            Id: 0,
            DeviceId: $"DEV-{infName}",
            DeviceName: infName,
            InfName: infName,
            DriverVersion: "1.0",
            BackupDirectory: directory,
            CreatedAt: createdAt));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class RecordingAuditLogger : IOperationAuditLogger
    {
        private readonly List<OperationAuditEntry> _entries = [];

        public IReadOnlyList<OperationAuditEntry> Entries => [.. _entries];

        public void Record(OperationAuditEntry entry) => _entries.Add(entry);
    }
}
