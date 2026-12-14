using System.Globalization;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using Microsoft.Data.Sqlite;

namespace DriverManager.Tests.Persistence;

public sealed class SqliteMigrationTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-mig-{Guid.NewGuid():N}");

    public SqliteMigrationTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task FreshDatabase_IsCreatedAtCurrentVersion()
    {
        string dbPath = Path.Combine(_tempDir, "fresh.db");
        var repository = new SqliteStateRepository(dbPath);

        await repository.InitializeAsync();

        Assert.Equal(SqliteSchema.CurrentVersion, await repository.GetSchemaVersionAsync());
        long id = await repository.AddHistoryAsync(CreateEntry());
        Assert.True(id > 0);
    }

    [Fact]
    public async Task LegacyVersion1Database_IsMigratedPreservingDataAndBackedUp()
    {
        string dbPath = Path.Combine(_tempDir, "legacy.db");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        await using (var seedConnection = new SqliteConnection(connectionString))
        {
            await seedConnection.OpenAsync();
            await SqliteSchema.ApplyUpToAsync(seedConnection, targetVersion: 1);

            await using var insert = seedConnection.CreateCommand();
            insert.CommandText = """
                INSERT INTO update_history
                    (device_id, device_name, previous_version, new_version, backup_path, operation_date, status, rollback_available, notes)
                VALUES
                    ('PCI\\VEN_10DE', 'NVIDIA RTX', '1.0.0', '1.1.0', NULL, '2026-01-01T00:00:00.0000000+00:00', 'Success', 1, NULL);
                """;
            await insert.ExecuteNonQueryAsync();
        }

        var repository = new SqliteStateRepository(dbPath);
        await repository.InitializeAsync();

        Assert.Equal(SqliteSchema.CurrentVersion, await repository.GetSchemaVersionAsync());

        IReadOnlyList<UpdateHistoryEntry> history = await repository.GetHistoryAsync();
        UpdateHistoryEntry entry = Assert.Single(history);
        Assert.Equal("NVIDIA RTX", entry.DeviceName);
        Assert.Equal("1.1.0", entry.NewVersion);

        Assert.Single(Directory.EnumerateFiles(_tempDir, "legacy.db.v1.*.bak"));

        await using var verifyConnection = new SqliteConnection(connectionString);
        await verifyConnection.OpenAsync();
        await using var indexQuery = verifyConnection.CreateCommand();
        indexQuery.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='ix_update_history_device';";
        Assert.Equal(1L, Convert.ToInt64(await indexQuery.ExecuteScalarAsync(), CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Initialize_IsIdempotent()
    {
        string dbPath = Path.Combine(_tempDir, "repeat.db");
        var repository = new SqliteStateRepository(dbPath);

        await repository.InitializeAsync();
        await repository.InitializeAsync();

        Assert.Equal(SqliteSchema.CurrentVersion, await repository.GetSchemaVersionAsync());
    }

    [Fact]
    public async Task NewerDatabaseVersion_IsRejectedWithClearMessage()
    {
        string dbPath = Path.Combine(_tempDir, "future.db");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        await using (var seedConnection = new SqliteConnection(connectionString))
        {
            await seedConnection.OpenAsync();
            await using var command = seedConnection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99;";
            await command.ExecuteNonQueryAsync();
        }

        var repository = new SqliteStateRepository(dbPath);

        OperationException error = await Assert.ThrowsAsync<OperationException>(() => repository.InitializeAsync());
        Assert.Equal(ErrorCode.DatabaseNewerVersion, error.ErrorCode);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static UpdateHistoryEntry CreateEntry() =>
        new(
            Id: 0,
            DeviceId: "PCI\\VEN_8086",
            DeviceName: "Intel Wi-Fi",
            PreviousVersion: "22.1",
            NewVersion: "23.0",
            BackupPath: null,
            OperationDate: DateTimeOffset.UtcNow,
            Status: OperationStatus.Success,
            RollbackAvailable: false,
            Notes: null);
}
