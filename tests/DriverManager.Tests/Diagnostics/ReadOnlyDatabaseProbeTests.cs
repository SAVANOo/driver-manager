using System.Security.Cryptography;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Diagnostics;

public sealed class ReadOnlyDatabaseProbeTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-doctor-{Guid.NewGuid():N}");

    public ReadOnlyDatabaseProbeTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task Inspect_MissingDatabase_DoesNotCreateFiles()
    {
        string dbPath = Path.Combine(_tempDir, "missing.db");
        var probe = new ReadOnlyDatabaseProbe(dbPath);

        DoctorDatabaseResult result = await probe.InspectAsync();

        Assert.False(result.Exists);
        Assert.False(File.Exists(dbPath));
        Assert.Empty(Directory.EnumerateFiles(_tempDir));
    }

    [Fact]
    public async Task Inspect_ValidDatabase_ReportsSchemaAndIntegrityWithoutWriting()
    {
        string dbPath = Path.Combine(_tempDir, "state.db");
        var repository = new SqliteStateRepository(dbPath);
        await repository.InitializeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        Dictionary<string, string> before = SnapshotDirectory();
        var probe = new ReadOnlyDatabaseProbe(dbPath);

        DoctorDatabaseResult result = await probe.InspectAsync();

        Dictionary<string, string> after = SnapshotDirectory();

        Assert.True(result.Exists);
        Assert.Equal(SqliteSchema.CurrentVersion, result.SchemaVersion);
        Assert.Equal(SqliteSchema.CurrentVersion, result.ExpectedSchemaVersion);
        Assert.True(result.IntegrityOk);
        Assert.Equal(DoctorStatus.Ok, result.Status);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Inspect_NewerSchema_ReportsError()
    {
        string dbPath = Path.Combine(_tempDir, "future.db");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dbPath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99;";
            await command.ExecuteNonQueryAsync();
        }

        DoctorDatabaseResult result = await new ReadOnlyDatabaseProbe(dbPath).InspectAsync();

        Assert.Equal(99, result.SchemaVersion);
        Assert.Equal(DoctorStatus.Error, result.Status);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private Dictionary<string, string> SnapshotDirectory() =>
        Directory.EnumerateFiles(_tempDir)
            .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                static path => Path.GetFileName(path),
                static path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
                StringComparer.OrdinalIgnoreCase);
}
