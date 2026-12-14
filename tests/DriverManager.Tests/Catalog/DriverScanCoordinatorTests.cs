using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Catalog;

public sealed class DriverScanCoordinatorTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStateRepository _repository;

    public DriverScanCoordinatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-coord-{Guid.NewGuid():N}");
        _repository = new SqliteStateRepository(Path.Combine(_tempDir, "state.db"));
    }

    [Fact]
    public async Task ScanAsync_RunsProvidersInParallel_ReportsProgress_AndToleratesFailingProvider()
    {
        var scanner = new FakeScanner();
        var coordinator = new DriverScanCoordinator(scanner, _repository, new VersionRankingEngine());

        var reports = new List<ScanProgress>();
        var progress = new SyncProgress<ScanProgress>(reports.Add);
        var partialCounts = new List<int>();

        var okProvider = new StaticProvider(ProviderSource.GameRuntime,
        [
            new DriverPackage(
                "winget:Microsoft.DirectX",
                ProviderSource.GameRuntime,
                "DirectX End-User Runtime",
                "Microsoft",
                [],
                "9.29.1974",
                null,
                null,
                null,
                SignatureStatus.Valid,
                false,
                "winget install Microsoft.DirectX",
                IsOptional: false)
        ]);

        var failingProvider = new ThrowingProvider();

        ScanCoordinatorResult result = await coordinator.ScanAsync(
            [okProvider, failingProvider],
            RankingPolicy.StabilityFirst,
            progress,
            partial => partialCounts.Add(partial.Candidates.Count),
            CancellationToken.None);

        Assert.Single(result.Inventory);
        Assert.Single(result.Candidates);
        Assert.Contains(reports, r => r.Percentage == 100);
        Assert.True(partialCounts.Count >= 2);
        Assert.Contains(1, partialCounts);
        Assert.NotNull(result.Timings);
        ProviderScanTiming? failed = result.Timings!.FindProvider("wua");
        Assert.NotNull(failed);
        Assert.False(failed!.Succeeded);
        Assert.Contains("Simulated provider failure", failed.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScanAsync_WhenWuaComFails_DoesNotAbortScanAndKeepsOtherProviders()
    {
        var coordinator = new DriverScanCoordinator(new FakeScanner(), _repository, new VersionRankingEngine());
        var failingWuaProvider = new WuaCatalogProvider(new ThrowingWuaSearcher());
        var okProvider = new StaticProvider(ProviderSource.GameRuntime,
        [
            new DriverPackage(
                "winget:Microsoft.DirectX",
                ProviderSource.GameRuntime,
                "DirectX End-User Runtime",
                "Microsoft",
                [],
                "9.29.1974",
                null,
                null,
                null,
                SignatureStatus.Valid,
                false,
                "winget install Microsoft.DirectX",
                IsOptional: false)
        ]);

        ScanCoordinatorResult result = await coordinator.ScanAsync(
            [failingWuaProvider, okProvider],
            RankingPolicy.StabilityFirst);

        Assert.Single(result.Inventory);
        Assert.Single(result.Candidates);
        Assert.Equal("winget:Microsoft.DirectX", result.Candidates[0].Package.PackageId);
    }

    [Fact]
    public async Task ScanAsync_ReflectsIgnoredAddedAndRemovedOnNextScan()
    {
        var coordinator = new DriverScanCoordinator(new FakeScanner(), _repository, new VersionRankingEngine());
        var provider = new StaticProvider(ProviderSource.WindowsUpdate,
        [
            new DriverPackage(
                "wua:1",
                ProviderSource.WindowsUpdate,
                "GPU Driver",
                "NVIDIA",
                ["PCI\\DEV1"],
                "2.0.0.0",
                null,
                null,
                null,
                SignatureStatus.Valid,
                false,
                null,
                IsOptional: false)
        ]);

        ScanCoordinatorResult before = await coordinator.ScanAsync(
            [provider], RankingPolicy.StabilityFirst, null, null, CancellationToken.None);
        Assert.Single(before.Candidates);

        await _repository.AddIgnoreAsync(@"PCI\DEV1");
        ScanCoordinatorResult ignored = await coordinator.ScanAsync(
            [provider], RankingPolicy.StabilityFirst, null, null, CancellationToken.None);
        Assert.Empty(ignored.Candidates);

        await _repository.RemoveIgnoreAsync(@"PCI\DEV1");
        ScanCoordinatorResult restored = await coordinator.ScanAsync(
            [provider], RankingPolicy.StabilityFirst, null, null, CancellationToken.None);
        Assert.Single(restored.Candidates);
    }

    [Fact]
    public async Task ScanAsync_RunsRepositoryOffCallerThreadAndDoesNotBlockCall()
    {
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var repository = new BlockingRepository(_repository, entered, release);
        var coordinator = new DriverScanCoordinator(new FakeScanner(), repository, new VersionRankingEngine());

        Task<ScanCoordinatorResult> scan = coordinator.ScanAsync(
            Array.Empty<IDriverCatalogProvider>(),
            RankingPolicy.StabilityFirst);

        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)), "GetIgnoredAsync deveria iniciar em background.");
        Assert.False(scan.IsCompleted, "ScanAsync não deve aguardar I/O síncrono do SQLite no thread chamador.");
        release.Set();
        ScanCoordinatorResult result = await scan;
        Assert.Single(result.Inventory);
    }

    [Fact]
    public async Task ScanAsync_RunsProviderSearchOffCallerThreadAndDoesNotBlockCall()
    {
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var provider = new BlockingProvider(entered, release);
        var coordinator = new DriverScanCoordinator(new FakeScanner(), _repository, new VersionRankingEngine());

        Task<ScanCoordinatorResult> scan = coordinator.ScanAsync(
            [provider],
            RankingPolicy.StabilityFirst);

        Assert.True(entered.Wait(TimeSpan.FromSeconds(2)), "SearchAsync do provedor deveria iniciar em background.");
        Assert.False(scan.IsCompleted, "ScanAsync não deve bloquear no trabalho síncrono do provedor.");
        release.Set();
        ScanCoordinatorResult result = await scan;
        Assert.Single(result.Inventory);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeScanner : IHardwareScanner
    {
        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeviceInventoryItem>>(
            [
                new DeviceInventoryItem(
                    new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
                    null)
            ]);
    }

    private sealed class StaticProvider(ProviderSource source, IReadOnlyList<DriverPackage> packages) : IDriverCatalogProvider
    {
        public ProviderSource Source => source;

        public Task<IReadOnlyList<DriverPackage>> SearchAsync(
            IReadOnlyList<DeviceInventoryItem> inventory,
            CancellationToken cancellationToken = default) => Task.FromResult(packages);
    }

    private sealed class ThrowingWuaSearcher : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online) =>
            throw new InvalidOperationException("COM unavailable");
    }

    private sealed class ThrowingProvider : IDriverCatalogProvider
    {
        public ProviderSource Source => ProviderSource.WindowsUpdate;

        public Task<IReadOnlyList<DriverPackage>> SearchAsync(
            IReadOnlyList<DeviceInventoryItem> inventory,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated provider failure");
    }

    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class BlockingRepository(
        IStateRepository inner,
        ManualResetEventSlim entered,
        ManualResetEventSlim release) : IStateRepository
    {
        public Task InitializeAsync(CancellationToken cancellationToken = default) => inner.InitializeAsync(cancellationToken);
        public Task<long> AddHistoryAsync(UpdateHistoryEntry entry, CancellationToken cancellationToken = default) => inner.AddHistoryAsync(entry, cancellationToken);
        public Task<IReadOnlyList<UpdateHistoryEntry>> GetHistoryAsync(int limit = 50, CancellationToken cancellationToken = default) => inner.GetHistoryAsync(limit, cancellationToken);
        public Task<UpdateHistoryEntry?> GetHistoryByIdAsync(long id, CancellationToken cancellationToken = default) => inner.GetHistoryByIdAsync(id, cancellationToken);
        public Task UpdateHistoryStatusAsync(long id, OperationStatus status, bool rollbackAvailable, string? notes = null, CancellationToken cancellationToken = default) => inner.UpdateHistoryStatusAsync(id, status, rollbackAvailable, notes, cancellationToken);
        public Task AddIgnoreAsync(string targetKey, string? reason = null, CancellationToken cancellationToken = default) => inner.AddIgnoreAsync(targetKey, reason, cancellationToken);
        public Task<bool> RemoveIgnoreAsync(string targetKey, CancellationToken cancellationToken = default) => inner.RemoveIgnoreAsync(targetKey, cancellationToken);
        public Task<bool> IsIgnoredAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default) => inner.IsIgnoredAsync(keys, cancellationToken);
        public Task<long> AddBackupAsync(BackupRecord record, CancellationToken cancellationToken = default) => inner.AddBackupAsync(record, cancellationToken);
        public Task<IReadOnlyList<BackupRecord>> GetBackupsAsync(string? deviceId = null, int limit = 200, CancellationToken cancellationToken = default) => inner.GetBackupsAsync(deviceId, limit, cancellationToken);
        public Task<BackupRecord?> GetLatestBackupForDeviceAsync(string deviceId, CancellationToken cancellationToken = default) => inner.GetLatestBackupForDeviceAsync(deviceId, cancellationToken);
        public Task<bool> DeleteBackupAsync(long id, CancellationToken cancellationToken = default) => inner.DeleteBackupAsync(id, cancellationToken);
        public Task ImportStateAsync(IReadOnlyList<UpdateHistoryEntry> history, IReadOnlyList<IgnoredUpdate> ignored, IReadOnlyList<BackupRecord> backups, CancellationToken cancellationToken = default) => inner.ImportStateAsync(history, ignored, backups, cancellationToken);
        public Task SetCacheAsync(CatalogCacheEntry entry, CancellationToken cancellationToken = default) => inner.SetCacheAsync(entry, cancellationToken);
        public Task<CatalogCacheEntry?> GetValidCacheAsync(string cacheKey, DateTimeOffset now, CancellationToken cancellationToken = default) => inner.GetValidCacheAsync(cacheKey, now, cancellationToken);
        public Task<IReadOnlyList<string>> PruneCacheAsync(DateTimeOffset now, TimeSpan maxAge, CancellationToken cancellationToken = default) => inner.PruneCacheAsync(now, maxAge, cancellationToken);
        public Task ClearCacheAsync(CancellationToken cancellationToken = default) => inner.ClearCacheAsync(cancellationToken);

        public Task<IReadOnlyList<IgnoredUpdate>> GetIgnoredAsync(CancellationToken cancellationToken = default)
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(5), cancellationToken);
            return inner.GetIgnoredAsync(cancellationToken);
        }
    }

    private sealed class BlockingProvider(ManualResetEventSlim entered, ManualResetEventSlim release) : IDriverCatalogProvider
    {
        public ProviderSource Source => ProviderSource.WindowsUpdate;

        public Task<IReadOnlyList<DriverPackage>> SearchAsync(
            IReadOnlyList<DeviceInventoryItem> inventory,
            CancellationToken cancellationToken = default)
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(5), cancellationToken);
            return Task.FromResult<IReadOnlyList<DriverPackage>>(Array.Empty<DriverPackage>());
        }
    }
}
