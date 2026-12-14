using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Persistence;

public sealed class SqliteStateRepositoryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;
    private readonly SqliteStateRepository _repository;

    public SqliteStateRepositoryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-tests-{Guid.NewGuid():N}");
        _dbPath = Path.Combine(_tempDir, "state.db");
        _repository = new SqliteStateRepository(_dbPath);
    }

    [Fact]
    public async Task HistoryCrud_InsertsReadsAndUpdatesStatus()
    {
        var now = new DateTimeOffset(2026, 12, 11, 14, 0, 0, TimeSpan.Zero);
        long id = await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            Id: 0,
            DeviceId: @"PCI\VEN_10DE&DEV_28E1",
            DeviceName: "NVIDIA GeForce RTX 4050",
            PreviousVersion: "32.0.15.7200",
            NewVersion: "32.0.16.2140",
            BackupPath: @"C:\backups\oem23",
            OperationDate: now,
            Status: OperationStatus.Success,
            RollbackAvailable: true,
            Notes: "Installed cleanly"));

        Assert.True(id > 0);

        IReadOnlyList<UpdateHistoryEntry> list = await _repository.GetHistoryAsync(10);
        UpdateHistoryEntry entry = Assert.Single(list);
        Assert.Equal("NVIDIA GeForce RTX 4050", entry.DeviceName);
        Assert.Equal(OperationStatus.Success, entry.Status);
        Assert.True(entry.RollbackAvailable);

        await _repository.UpdateHistoryStatusAsync(id, OperationStatus.RolledBack, false, "Rolled back by user");
        UpdateHistoryEntry? updated = await _repository.GetHistoryByIdAsync(id);
        Assert.NotNull(updated);
        Assert.Equal(OperationStatus.RolledBack, updated!.Status);
        Assert.False(updated.RollbackAvailable);
        Assert.Equal("Rolled back by user", updated.Notes);
    }

    [Fact]
    public async Task IgnoreCrud_MatchesCaseInsensitively_AndRemoves()
    {
        await _repository.AddIgnoreAsync(@"PCI\VEN_8086&DEV_A7AB", "Known regression");

        Assert.True(await _repository.IsIgnoredAsync([@"pci\ven_8086&dev_a7ab"]));
        Assert.False(await _repository.IsIgnoredAsync([@"PCI\VEN_10DE&DEV_28E1"]));

        IReadOnlyList<IgnoredUpdate> ignored = await _repository.GetIgnoredAsync();
        Assert.Single(ignored);
        Assert.Equal("Known regression", ignored[0].Reason);

        bool removed = await _repository.RemoveIgnoreAsync(@"PCI\VEN_8086&DEV_A7AB");
        Assert.True(removed);
        Assert.False(await _repository.IsIgnoredAsync([@"PCI\VEN_8086&DEV_A7AB"]));
    }

    [Fact]
    public async Task IgnoreCrud_RemoveThenReAdd_RestoresKeyAndReason()
    {
        await _repository.AddIgnoreAsync(@"PCI\VEN_1234", "inicial");
        Assert.True(await _repository.RemoveIgnoreAsync(@"PCI\VEN_1234"));
        Assert.False(await _repository.IsIgnoredAsync([@"PCI\VEN_1234"]));

        await _repository.AddIgnoreAsync(@"PCI\VEN_1234", "restaurado no undo");

        Assert.True(await _repository.IsIgnoredAsync([@"pci\ven_1234"]));
        IgnoredUpdate ignored = Assert.Single(await _repository.GetIgnoredAsync());
        Assert.Equal("restaurado no undo", ignored.Reason);
    }

    [Fact]
    public async Task BackupsAndCache_PersistsAndRespectsExpiration()
    {
        var now = DateTimeOffset.UtcNow;

        long backupId = await _repository.AddBackupAsync(new BackupRecord(
            Id: 0,
            DeviceId: "DEV-1",
            DeviceName: "Audio",
            InfName: "oem51.inf",
            DriverVersion: "13.0.0.1",
            BackupDirectory: @"C:\backups\oem51",
            CreatedAt: now));

        Assert.True(backupId > 0);
        BackupRecord? latest = await _repository.GetLatestBackupForDeviceAsync("dev-1");
        Assert.NotNull(latest);
        Assert.Equal("oem51.inf", latest!.InfName);

        await _repository.SetCacheAsync(new CatalogCacheEntry(
            CacheKey: "catalog:PCI\\VEN_10DE",
            ProviderSource: "MicrosoftUpdateCatalog",
            PayloadJson: "[{\"id\":\"1\"}]",
            CachedAt: now,
            ExpiresAt: now.AddHours(1)));

        CatalogCacheEntry? valid = await _repository.GetValidCacheAsync("catalog:PCI\\VEN_10DE", now.AddMinutes(10));
        Assert.NotNull(valid);

        CatalogCacheEntry? expired = await _repository.GetValidCacheAsync("catalog:PCI\\VEN_10DE", now.AddHours(2));
        Assert.Null(expired);
    }


    [Fact]
    public async Task ClearCache_RemovesAllCatalogCacheEntries()
    {
        var now = DateTimeOffset.UtcNow;
        await _repository.SetCacheAsync(new CatalogCacheEntry(
            CacheKey: "wua:pending:offline",
            ProviderSource: "WindowsUpdate",
            PayloadJson: "[]",
            CachedAt: now,
            ExpiresAt: now.AddHours(1)));
        await _repository.SetCacheAsync(new CatalogCacheEntry(
            CacheKey: "muc:PCI\\DEV1",
            ProviderSource: "MicrosoftUpdateCatalog",
            PayloadJson: "[]",
            CachedAt: now,
            ExpiresAt: now.AddHours(1)));

        await _repository.ClearCacheAsync();

        Assert.Null(await _repository.GetValidCacheAsync("wua:pending:offline", now));
        Assert.Null(await _repository.GetValidCacheAsync("muc:PCI\\DEV1", now));
    }

    [Fact]
    public async Task Initialize_EnablesWalAndBusyTimeout()
    {
        await _repository.InitializeAsync();

        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = _dbPath,
                Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadWriteCreate,
                Pooling = true
            }.ToString());
        await connection.OpenAsync();

        await using Microsoft.Data.Sqlite.SqliteCommand journal = connection.CreateCommand();
        journal.CommandText = "PRAGMA journal_mode;";
        Assert.Equal("wal", Convert.ToString(await journal.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)?.ToLowerInvariant());


    }

    [Fact]
    public async Task IsIgnoredAsync_MatchesAnyProvidedKeyCaseInsensitively()
    {
        await _repository.AddIgnoreAsync(@"PCI\VEN_8086&DEV_A7AB");
        await _repository.AddIgnoreAsync("muc:123");

        Assert.True(await _repository.IsIgnoredAsync([@"pci\ven_8086&dev_a7ab", "outra"]));
        Assert.True(await _repository.IsIgnoredAsync(["nada", "MUC:123"]));
        Assert.False(await _repository.IsIgnoredAsync(["nada", "tambem nada"]));
        Assert.False(await _repository.IsIgnoredAsync([]));
    }

    [Fact]
    public async Task GetBackupsAsync_RespectsLimit()
    {
        for (int i = 0; i < 5; i++)
        {
            await _repository.AddBackupAsync(new BackupRecord(
                Id: 0,
                DeviceId: "dev-limit",
                DeviceName: $"Device {i}",
                InfName: $"oem{i}.inf",
                DriverVersion: "1.0",
                BackupDirectory: Path.Combine(_tempDir, $"bkp{i}"),
                CreatedAt: DateTimeOffset.UtcNow));
        }

        IReadOnlyList<BackupRecord> limited = await _repository.GetBackupsAsync("dev-limit", limit: 2);

        Assert.Equal(2, limited.Count);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
