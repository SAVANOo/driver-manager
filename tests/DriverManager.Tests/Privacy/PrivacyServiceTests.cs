using System.Text.Json;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Privacy;

namespace DriverManager.Tests.Privacy;

public sealed class PrivacyServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"dm-privacy-{Guid.NewGuid():N}");
    private readonly string _databasePath;
    private readonly SqliteStateRepository _repository;

    public PrivacyServiceTests()
    {
        Directory.CreateDirectory(_tempRoot);
        _databasePath = Path.Combine(_tempRoot, "state.db");
        _repository = new SqliteStateRepository(_databasePath);
    }

    [Fact]
    public async Task Export_WritesHistoryIgnoredAndBackupRecordsAsJson()
    {
        await SeedDataAsync();
        var service = new PrivacyService(_repository, _tempRoot);
        string exportPath = Path.Combine(_tempRoot, "exports", "privacy.json");

        string path = await service.ExportAsync(exportPath);

        Assert.Equal(exportPath, path);
        Assert.True(File.Exists(exportPath));

        using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(exportPath));
        JsonElement root = document.RootElement;
        Assert.Equal(1, root.GetProperty("SchemaVersion").GetInt32());
        Assert.Single(root.GetProperty("History").EnumerateArray());
        Assert.Single(root.GetProperty("IgnoredUpdates").EnumerateArray());
        Assert.Single(root.GetProperty("Backups").EnumerateArray());
    }

    [Fact]
    public async Task Erase_WithoutBackups_ClearsDataAndLogsButKeepsBackupFolders()
    {
        await SeedDataAsync();
        string backupFolder = CreateBackupFolder();
        CreateLogFiles();
        string schemaBackup = Path.Combine(_tempRoot, "state.db.v1.20260101000000.bak");
        await File.WriteAllTextAsync(schemaBackup, "old-schema");
        var service = new PrivacyService(_repository, _tempRoot);

        PrivacyEraseResult result = await service.EraseAsync(includeBackups: false);

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(0, result.BackupDirectoriesRemoved);
        Assert.False(File.Exists(schemaBackup));
        Assert.Empty(Directory.GetFiles(Path.Combine(_tempRoot, "logs")));
        Assert.True(Directory.Exists(backupFolder));
        Assert.Empty(await _repository.GetHistoryAsync(50));
        Assert.Empty(await _repository.GetIgnoredAsync());
        Assert.Empty(await _repository.GetBackupsAsync());
        Assert.Null(await _repository.GetValidCacheAsync("catalog:test", DateTimeOffset.UtcNow));
        Assert.True(result.DatabaseFilesRemoved >= 1);
        Assert.Equal(2, result.LogFilesRemoved);
    }

    [Fact]
    public async Task Erase_WithBackups_RemovesManagedBackupFolders()
    {
        await SeedDataAsync();
        string backupFolder = CreateBackupFolder();
        CreateLogFiles();
        var service = new PrivacyService(_repository, _tempRoot);

        PrivacyEraseResult result = await service.EraseAsync(includeBackups: true);

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(1, result.BackupDirectoriesRemoved);
        Assert.False(Directory.Exists(backupFolder));
    }

    private async Task SeedDataAsync()
    {
        await _repository.InitializeAsync();
        await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            0,
            "PCI\\VEN_10DE",
            "GPU",
            "1.0",
            "2.0",
            null,
            DateTimeOffset.UtcNow,
            OperationStatus.Success,
            false,
            null));
        await _repository.AddIgnoreAsync("PCI\\VEN_10DE", "teste");
        await _repository.AddBackupAsync(new BackupRecord(
            0,
            "PCI\\VEN_10DE",
            "GPU",
            "oem1.inf",
            "1.0",
            Path.Combine(_tempRoot, "backups", "sample"),
            DateTimeOffset.UtcNow));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await _repository.SetCacheAsync(new CatalogCacheEntry(
            "catalog:test",
            "MicrosoftUpdateCatalog",
            "[]",
            now,
            now.AddHours(1)));
    }

    private string CreateBackupFolder()
    {
        string folder = Path.Combine(_tempRoot, "backups", "20260101-000000_gpu");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "oem1.inf"), "[Version]");
        return folder;
    }

    private void CreateLogFiles()
    {
        string logs = Path.Combine(_tempRoot, "logs");
        Directory.CreateDirectory(logs);
        File.WriteAllText(Path.Combine(logs, "driver-manager-20260101.log"), "{}");
        File.WriteAllText(Path.Combine(logs, "operations.log"), "{}");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
