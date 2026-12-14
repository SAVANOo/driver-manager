using DriverManager.Core.Hardware;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Hardware;

public sealed class NativePnpDataSourceTests
{
    private static readonly RawPnpEntity[] FixtureEntities =
    [
        new(
            DeviceId: @"PCI\VEN_10DE&DEV_28A1\1",
            Name: "NVIDIA GeForce RTX 4050",
            Manufacturer: "NVIDIA",
            PnpClass: "Display",
            ConfigManagerErrorCode: 0,
            HardwareIds: [@"PCI\VEN_10DE&DEV_28A1"],
            CompatibleIds: [@"PCI\CC_030000"]),
        new(
            DeviceId: @"USB\VID_9999&PID_0001\5",
            Name: "Mouse Desconectado",
            Manufacturer: "Logitech",
            PnpClass: "HIDClass",
            ConfigManagerErrorCode: 45,
            HardwareIds: [],
            CompatibleIds: []),
        new(
            DeviceId: @"PCI\VEN_8086&DEV_0001\2",
            Name: "Dispositivo Desconhecido",
            Manufacturer: null,
            PnpClass: null,
            ConfigManagerErrorCode: 28,
            HardwareIds: [@"PCI\VEN_8086&DEV_0001"],
            CompatibleIds: [])
    ];

    private static readonly RawSignedDriver[] FixtureDrivers =
    [
        new(
            DeviceId: @"PCI\VEN_10DE&DEV_28A1\1",
            DriverVersion: "32.0.15.7200",
            RawDriverDate: "20250115000000.000000-000",
            DriverProviderName: "NVIDIA",
            InfName: "oem12.inf",
            IsSigned: true),
        new(
            DeviceId: @"PCI\VEN_8086&DEV_0001\2",
            DriverVersion: "1.2.3.4",
            RawDriverDate: "20240301000000.000000-000",
            DriverProviderName: "Intel",
            InfName: "oem20.inf",
            IsSigned: true)
    ];

    [Fact]
    public async Task FixtureParity_NativeMatchesWmiCountAndDeviceIds()
    {
        var native = new NativePnpDataSource(new FixtureNativeEnumerator(FixtureEntities, FixtureDrivers));
        var wmiFixture = new FixtureWmiDataSource(FixtureEntities, FixtureDrivers);

        IReadOnlyList<RawPnpEntity> nativeEntities = native.ReadEntities();
        IReadOnlyList<RawPnpEntity> wmiEntities = wmiFixture.ReadEntities();

        Assert.Equal(wmiEntities.Count, nativeEntities.Count);
        Assert.Equal(
            wmiEntities.Select(e => e.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase),
            nativeEntities.Select(e => e.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase));

        IReadOnlyList<RawSignedDriver> nativeDrivers = native.ReadSignedDrivers();
        IReadOnlyList<RawSignedDriver> wmiDrivers = wmiFixture.ReadSignedDrivers();
        Assert.Equal(wmiDrivers.Count, nativeDrivers.Count);
        Assert.Equal(
            wmiDrivers.Select(d => d.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase),
            nativeDrivers.Select(d => d.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase));

        IReadOnlyList<DeviceInventoryItem> nativeInventory = await new WmiHardwareScanner(native).ScanAsync();
        IReadOnlyList<DeviceInventoryItem> wmiInventory = await new WmiHardwareScanner(wmiFixture).ScanAsync();

        Assert.Equal(wmiInventory.Count, nativeInventory.Count);
        Assert.Equal(
            wmiInventory.Select(i => i.Device.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase),
            nativeInventory.Select(i => i.Device.DeviceId).OrderBy(id => id, StringComparer.OrdinalIgnoreCase));
        Assert.Equal(
            wmiInventory.Select(i => i.Device.Status),
            nativeInventory.Select(i => i.Device.Status));
    }

    [Fact]
    public void Fallback_UsesWmiWhenNativeFails_AndStopsCallingBrokenPrimary()
    {
        var primary = new ThrowingPnpDataSource();
        var fallback = new FixtureWmiDataSource(FixtureEntities, FixtureDrivers);
        var selector = new FallbackPnpDataSource(primary, fallback);

        IReadOnlyList<RawPnpEntity> entities = selector.ReadEntities();
        IReadOnlyList<RawSignedDriver> drivers = selector.ReadSignedDrivers();

        Assert.Equal(FixtureEntities.Length, entities.Count);
        Assert.Equal(FixtureDrivers.Length, drivers.Count);
        Assert.True(selector.IsUsingFallback);
        Assert.Equal(1, primary.ReadEntitiesCalls);
        Assert.Equal(0, primary.ReadSignedDriversCalls);

        _ = selector.ReadEntities();
        Assert.Equal(1, primary.ReadEntitiesCalls);
    }

    [Fact]
    public void Selector_CreateDefault_ReturnsFallbackDataSource()
    {
        IPnpDataSource source = PnpDataSourceSelector.CreateDefault();

        Assert.IsType<FallbackPnpDataSource>(source);
    }

    [Theory]
    [InlineData("20250115000000.000000-000", "20250115")]
    [InlineData("1-15-2025", "20250115")]
    [InlineData("2025-01-15", "20250115")]
    public void NormalizeDriverDate_ConvertsWmiAndRegistryFormats(string raw, string expected)
    {
        Assert.Equal(expected, SetupApiPnpEnumerator.NormalizeDriverDate(raw));
    }

    [Fact]
    public void ParseMultiString_SplitsNullSeparatedValues()
    {
        byte[] buffer = System.Text.Encoding.Unicode.GetBytes("PCI\\VEN_10DE&DEV_28A1\0PCI\\CC_030000\0\0");

        string[] values = SetupApiPnpEnumerator.ParseMultiString(buffer);

        Assert.Equal([@"PCI\VEN_10DE&DEV_28A1", @"PCI\CC_030000"], values);
    }

    private sealed class FixtureNativeEnumerator(
        IReadOnlyList<RawPnpEntity> entities,
        IReadOnlyList<RawSignedDriver> drivers) : INativePnpEnumerator
    {
        public PnpDataSourceSnapshot ReadSnapshot() => new(entities, drivers);
    }

    private sealed class FixtureWmiDataSource(
        IReadOnlyList<RawPnpEntity> entities,
        IReadOnlyList<RawSignedDriver> drivers) : IPnpDataSource
    {
        public IReadOnlyList<RawPnpEntity> ReadEntities() => entities;
        public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() => drivers;
    }

    private sealed class ThrowingPnpDataSource : IPnpDataSource
    {
        public int ReadEntitiesCalls { get; private set; }
        public int ReadSignedDriversCalls { get; private set; }

        public IReadOnlyList<RawPnpEntity> ReadEntities()
        {
            ReadEntitiesCalls++;
            throw new InvalidOperationException("native unavailable");
        }

        public IReadOnlyList<RawSignedDriver> ReadSignedDrivers()
        {
            ReadSignedDriversCalls++;
            throw new InvalidOperationException("native unavailable");
        }
    }
}
