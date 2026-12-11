using DriverManager.Core.Catalog;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Catalog;

public sealed class WuaCatalogProviderTests
{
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

    private sealed class FakeWuaSearcher(IReadOnlyList<RawWuaDriverUpdate> updates) : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online) => updates;
    }

    private sealed class ThrowingWuaSearcher : IWuaSearcher
    {
        public IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online) =>
            throw new InvalidOperationException("COM unavailable");
    }
}
