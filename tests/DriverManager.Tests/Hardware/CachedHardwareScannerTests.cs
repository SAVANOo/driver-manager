using DriverManager.Core.Hardware;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Hardware;

public sealed class CachedHardwareScannerTests
{
    private static readonly DeviceInventoryItem[] Inventory =
    [
        new(
            new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
            null)
    ];

    [Fact]
    public async Task ScanAsync_TwiceWithinTtl_EnumeratesOnlyOnce()
    {
        var inner = new CountingScanner(Inventory);
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var scanner = new CachedHardwareScanner(inner, TimeSpan.FromSeconds(60), clock);

        IReadOnlyList<DeviceInventoryItem> first = await scanner.ScanAsync();
        clock.Advance(TimeSpan.FromSeconds(30));
        IReadOnlyList<DeviceInventoryItem> second = await scanner.ScanAsync();

        Assert.Equal(1, inner.Calls);
        Assert.Single(first);
        Assert.Single(second);
    }

    [Fact]
    public async Task ScanAsync_AfterTtlExpires_Reenumerates()
    {
        var inner = new CountingScanner(Inventory);
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var scanner = new CachedHardwareScanner(inner, TimeSpan.FromSeconds(60), clock);

        await scanner.ScanAsync();
        clock.Advance(TimeSpan.FromSeconds(61));
        await scanner.ScanAsync();

        Assert.Equal(2, inner.Calls);
    }

    [Fact]
    public async Task RefreshAsync_WithinTtl_ForcesReenumeration()
    {
        var inner = new CountingScanner(Inventory);
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var scanner = new CachedHardwareScanner(inner, TimeSpan.FromSeconds(60), clock);

        await scanner.ScanAsync();
        await scanner.RefreshAsync();
        await scanner.ScanAsync();

        Assert.Equal(2, inner.Calls);
    }

    [Fact]
    public async Task Invalidate_SimulatingPnpEvent_ReenumeratesOnNextScan()
    {
        var inner = new CountingScanner(Inventory);
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var scanner = new CachedHardwareScanner(inner, TimeSpan.FromSeconds(60), clock);

        await scanner.ScanAsync();
        scanner.Invalidate();
        await scanner.ScanAsync();

        Assert.Equal(2, inner.Calls);
    }

    [Fact]
    public void Constructor_RejectsNonPositiveTtl()
    {
        var inner = new CountingScanner(Inventory);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CachedHardwareScanner(inner, TimeSpan.Zero));
    }

    private sealed class CountingScanner(IReadOnlyList<DeviceInventoryItem> inventory) : IHardwareScanner
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(inventory);
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
