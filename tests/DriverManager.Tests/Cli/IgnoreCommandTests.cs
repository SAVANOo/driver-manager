using DriverManager.Cli.Commands;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Cli;

public sealed class IgnoreCommandTests
{
    [Fact]
    public async Task List_WithJson_ReturnsZero()
    {
        var repository = new FakeRepository([new IgnoredUpdate(1, "PCI\\VEN_10DE", "teste", DateTimeOffset.UtcNow)]);

        int exitCode = await IgnoreCommand.RunAsync(["list", "--json"], repository);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task List_WithUnknownOption_ReturnsOne()
    {
        int exitCode = await IgnoreCommand.RunAsync(["list", "--nope"], new FakeRepository([]));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Add_WithoutKey_ReturnsOneAndDoesNotPersist()
    {
        var repository = new FakeRepository([]);

        int exitCode = await IgnoreCommand.RunAsync(["add"], repository);

        Assert.Equal(1, exitCode);
        Assert.Empty(repository.Added);
    }

    [Fact]
    public async Task Add_WithKeyAndReason_PersistsAndReturnsZero()
    {
        var repository = new FakeRepository([]);

        int exitCode = await IgnoreCommand.RunAsync(["add", "PCI\\VEN_10DE", "--reason", "falha conhecida"], repository);

        Assert.Equal(0, exitCode);
        (string Key, string? Reason) added = Assert.Single(repository.Added);
        Assert.Equal("PCI\\VEN_10DE", added.Key);
        Assert.Equal("falha conhecida", added.Reason);
    }

    [Fact]
    public async Task Add_WithUnknownOption_ReturnsOne()
    {
        int exitCode = await IgnoreCommand.RunAsync(["add", "key", "--wat"], new FakeRepository([]));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Remove_WithoutKey_ReturnsOne()
    {
        int exitCode = await IgnoreCommand.RunAsync(["remove"], new FakeRepository([]));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Remove_ExistingKey_ReturnsZero()
    {
        var repository = new FakeRepository([]) { RemovableKey = "PCI\\VEN_10DE" };

        int exitCode = await IgnoreCommand.RunAsync(["remove", "PCI\\VEN_10DE"], repository);

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Remove_UnknownKey_ReturnsOne()
    {
        int exitCode = await IgnoreCommand.RunAsync(["remove", "missing"], new FakeRepository([]));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task InvalidSubcommand_ReturnsOne()
    {
        int exitCode = await IgnoreCommand.RunAsync(["nuke"], new FakeRepository([]));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Help_ReturnsZero()
    {
        int exitCode = await IgnoreCommand.RunAsync(["--help"], new FakeRepository([]));

        Assert.Equal(0, exitCode);
    }

    private sealed class FakeRepository(IReadOnlyList<IgnoredUpdate> ignored) : IStateRepository
    {
        public List<(string Key, string? Reason)> Added { get; } = [];

        public string? RemovableKey { get; init; }

        public Task<IReadOnlyList<IgnoredUpdate>> GetIgnoredAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ignored);

        public Task AddIgnoreAsync(string targetKey, string? reason = null, CancellationToken cancellationToken = default)
        {
            Added.Add((targetKey, reason));
            return Task.CompletedTask;
        }

        public Task<bool> RemoveIgnoreAsync(string targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Equals(targetKey, RemovableKey, StringComparison.Ordinal));

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<long> AddHistoryAsync(UpdateHistoryEntry entry, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<UpdateHistoryEntry>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<UpdateHistoryEntry?> GetHistoryByIdAsync(long id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task UpdateHistoryStatusAsync(long id, OperationStatus status, bool rollbackAvailable, string? notes = null, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> IsIgnoredAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<long> AddBackupAsync(BackupRecord record, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<BackupRecord>> GetBackupsAsync(string? deviceId = null, int limit = 200, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<BackupRecord?> GetLatestBackupForDeviceAsync(string deviceId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<bool> DeleteBackupAsync(long id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task ImportStateAsync(
            IReadOnlyList<UpdateHistoryEntry> history,
            IReadOnlyList<IgnoredUpdate> ignored,
            IReadOnlyList<BackupRecord> backups,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task SetCacheAsync(CatalogCacheEntry entry, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<CatalogCacheEntry?> GetValidCacheAsync(string cacheKey, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<string>> PruneCacheAsync(DateTimeOffset now, TimeSpan maxAge, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task ClearCacheAsync(CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
