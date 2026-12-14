using DriverManager.Core.Catalog;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Catalog;

public sealed class WuaCatalogProviderTests : IDisposable
{
    private readonly List<string> _tempDirs = [];

    [Fact]
    public async Task SearchAsync_ConvertsWuaUpdatesIntoDriverPackages()
    {
        var fakeSearcher = new FakeWuaSearcher(
        [
            new RawWuaDriverUpdate(
                UpdateId: "abc-123",
                Title: "Intel Corporation - Display - 32.0.101.7080",
                DriverManufacturer: "Intel Corporation",
                DriverHardwareId: @"PCI\VEN_8086&DEV_A7AB",
                DriverVerDate: new DateTime(2026, 2, 10),
                DriverModel: "Intel(R) Graphics",
                DriverClass: "Display")
        ]);

        var provider = new WuaCatalogProvider(fakeSearcher, online: false);
        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync([]);

        DriverPackage pkg = Assert.Single(packages);
        Assert.Equal("wua:abc-123", pkg.PackageId);
        Assert.Equal(ProviderSource.WindowsUpdate, pkg.Source);
        Assert.Equal("32.0.101.7080", pkg.Version);
        Assert.Equal(new DateOnly(2026, 2, 10), pkg.ReleaseDate);
        Assert.True(pkg.IsWhql);
        Assert.Contains(@"PCI\VEN_8086&DEV_A7AB", pkg.MatchingHardwareIds);
    }

    [Fact]
    public async Task SearchAsync_WhenSearcherThrows_ReturnsEmptyGracefully()
    {
        var provider = new WuaCatalogProvider(new ThrowingWuaSearcher());
        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync([]);
        Assert.Empty(packages);
    }

    [Fact]
    public async Task SearchAsync_WhenComHangs_ReturnsEmptyAfterTimeout()
    {
        using var release = new ManualResetEventSlim(false);
        var provider = new WuaCatalogProvider(
            new BlockingWuaSearcher(release),
            online: false,
            repository: null,
            cacheTtl: null,
            timeProvider: null,
            comTimeout: TimeSpan.FromMilliseconds(100));

        Task<IReadOnlyList<DriverPackage>> search = provider.SearchAsync([]);
        Task completed = await Task.WhenAny(search, Task.Delay(TimeSpan.FromSeconds(3)));

        Assert.Same(search, completed);
        Assert.Empty(await search);
        release.Set();
    }

    [Fact]
    public async Task SearchAsync_SecondScanWithinTtl_UsesCatalogCacheWithoutCallingWua()
    {
        var searcher = new CountingWuaSearcher(
        [
            new RawWuaDriverUpdate(
                UpdateId: "abc-123",
                Title: "Intel Corporation - Display - 32.0.101.7080",
                DriverManufacturer: "Intel Corporation",
                DriverHardwareId: @"PCI\VEN_8086&DEV_A7AB",
                DriverVerDate: new DateTime(2026, 2, 10),
                DriverModel: "Intel(R) Graphics",
                DriverClass: "Display")
        ]);
        SqliteStateRepository repository = CreateRepository();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var provider = new WuaCatalogProvider(searcher, online: false, repository, TimeSpan.FromMinutes(30), clock);

        IReadOnlyList<DriverPackage> first = await provider.SearchAsync([]);
        clock.Advance(TimeSpan.FromMinutes(10));
        IReadOnlyList<DriverPackage> second = await provider.SearchAsync([]);

        Assert.Equal(1, searcher.Calls);
        Assert.Single(first);
        Assert.Equal(first[0].PackageId, second[0].PackageId);
        Assert.Equal(first[0].Title, second[0].Title);
    }

    [Fact]
    public async Task SearchAsync_AfterTtlExpires_CallsWuaAgain()
    {
        var searcher = new CountingWuaSearcher(
        [
            new RawWuaDriverUpdate(
                UpdateId: "abc-123",
                Title: "Intel Corporation - Display - 32.0.101.7080",
                DriverManufacturer: "Intel Corporation",
                DriverHardwareId: @"PCI\VEN_8086&DEV_A7AB",
                DriverVerDate: new DateTime(2026, 2, 10),
                DriverModel: "Intel(R) Graphics",
                DriverClass: "Display")
        ]);
        SqliteStateRepository repository = CreateRepository();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var provider = new WuaCatalogProvider(searcher, online: false, repository, TimeSpan.FromMinutes(30), clock);

        await provider.SearchAsync([]);
        clock.Advance(TimeSpan.FromMinutes(31));
        await provider.SearchAsync([]);

        Assert.Equal(2, searcher.Calls);
    }

    [Fact]
    public async Task SearchAsync_AfterManualCacheClear_CallsWuaAgain()
    {
        var searcher = new CountingWuaSearcher(
        [
            new RawWuaDriverUpdate(
                UpdateId: "abc-123",
                Title: "Intel Corporation - Display - 32.0.101.7080",
                DriverManufacturer: "Intel Corporation",
                DriverHardwareId: @"PCI\VEN_8086&DEV_A7AB",
                DriverVerDate: new DateTime(2026, 2, 10),
                DriverModel: "Intel(R) Graphics",
                DriverClass: "Display")
        ]);
        SqliteStateRepository repository = CreateRepository();
        var provider = new WuaCatalogProvider(searcher, online: false, repository);

        await provider.SearchAsync([]);
        await repository.ClearCacheAsync();
        await provider.SearchAsync([]);

        Assert.Equal(2, searcher.Calls);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string dir in _tempDirs)
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    private SqliteStateRepository CreateRepository()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"dm-wua-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _tempDirs.Add(dir);
        return new SqliteStateRepository(Path.Combine(dir, "state.db"));
    }

    private sealed class CountingWuaSearcher(IReadOnlyList<RawWuaDriverUpdate> updates) : IWuaSearcher
    {
        public int Calls { get; private set; }

        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online)
        {
            Calls++;
            return updates;
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    private sealed class FakeWuaSearcher(IReadOnlyList<RawWuaDriverUpdate> updates) : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online) => updates;
    }

    private sealed class ThrowingWuaSearcher : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online) =>
            throw new InvalidOperationException("COM unavailable");
    }

    private sealed class BlockingWuaSearcher(ManualResetEventSlim release) : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online)
        {
            release.Wait(TimeSpan.FromSeconds(5));
            return Array.Empty<RawWuaDriverUpdate>();
        }
    }
}
