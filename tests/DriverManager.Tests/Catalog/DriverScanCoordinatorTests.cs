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
}
