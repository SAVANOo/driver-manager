using DriverManager.Core.Hardware;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Hardware;

public sealed class WmiHardwareScannerTests
{
    [Fact]
    public async Task ScanAsync_JoinsEntitiesAndDriversCaseInsensitively_AndMapsStatuses()
    {
        var fakeDataSource = new FakePnpDataSource(
            entities:
            [
                new RawPnpEntity(
                    DeviceId: @"PCI\VEN_10DE&DEV_28A1\1",
                    Name: "NVIDIA GeForce RTX 4050",
                    Manufacturer: "NVIDIA",
                    PnpClass: "Display",
                    ConfigManagerErrorCode: 0,
                    HardwareIds: [@"PCI\VEN_10DE&DEV_28A1"],
                    CompatibleIds: [@"PCI\CC_030000"]),
                new RawPnpEntity(
                    DeviceId: @"PCI\VEN_8086&DEV_0001\2",
                    Name: "Dispositivo Desconhecido",
                    Manufacturer: null,
                    PnpClass: null,
                    ConfigManagerErrorCode: 28,
                    HardwareIds: [@"PCI\VEN_8086&DEV_0001"],
                    CompatibleIds: []),
                new RawPnpEntity(
                    DeviceId: @"USB\VID_1234&PID_5678\3",
                    Name: "Controlador Audio",
                    Manufacturer: "Realtek",
                    PnpClass: "MEDIA",
                    ConfigManagerErrorCode: 43,
                    HardwareIds: [],
                    CompatibleIds: []),
                new RawPnpEntity(
                    DeviceId: @"ACPI\PNP0A08\4",
                    Name: "Adaptador Desabilitado",
                    Manufacturer: "Microsoft",
                    PnpClass: "System",
                    ConfigManagerErrorCode: 22,
                    HardwareIds: [],
                    CompatibleIds: []),
                new RawPnpEntity(
                    DeviceId: @"USB\VID_9999&PID_0001\5",
                    Name: "Mouse Desconectado",
                    Manufacturer: "Logitech",
                    PnpClass: "HIDClass",
                    ConfigManagerErrorCode: 45,
                    HardwareIds: [],
                    CompatibleIds: [])
            ],
            signedDrivers:
            [
                new RawSignedDriver(
                    DeviceId: @"pci\ven_10de&dev_28a1\1",
                    DriverVersion: "32.0.15.7200",
                    RawDriverDate: "20250115000000.000000-000",
                    DriverProviderName: "NVIDIA",
                    InfName: "oem12.inf",
                    IsSigned: true),
                new RawSignedDriver(
                    DeviceId: @"pci\ven_10de&dev_28a1\1",
                    DriverVersion: "99.99.99.99",
                    RawDriverDate: "20260101000000.000000-000",
                    DriverProviderName: "Duplicate",
                    InfName: "oem99.inf",
                    IsSigned: false)
            ]);

        var scanner = new WmiHardwareScanner(fakeDataSource);

        IReadOnlyList<DeviceInventoryItem> items = await scanner.ScanAsync();

        Assert.Equal(5, items.Count);

        // Ordered by DeviceClass (null last), then Name: Display -> HIDClass -> MEDIA -> System -> null
        Assert.Equal("Display", items[0].Device.DeviceClass);
        Assert.Equal(DeviceStatus.Ok, items[0].Device.Status);
        Assert.NotNull(items[0].InstalledDriver);
        Assert.Equal("32.0.15.7200", items[0].InstalledDriver!.DriverVersion);
        Assert.Equal(new DateOnly(2025, 1, 15), items[0].InstalledDriver!.DriverDate);
        Assert.Equal("oem12.inf", items[0].InstalledDriver!.InfName);
        Assert.True(items[0].InstalledDriver!.IsSigned);

        Assert.Equal(DeviceStatus.Disconnected, items[1].Device.Status);
        Assert.Equal(DeviceStatus.Faulty, items[2].Device.Status);
        Assert.Equal(DeviceStatus.Disabled, items[3].Device.Status);

        Assert.Null(items[4].Device.DeviceClass);
        Assert.Equal(DeviceStatus.MissingDriver, items[4].Device.Status);
        Assert.Null(items[4].InstalledDriver);
    }

    [Fact]
    public async Task ScanAsync_NullErrorCodeWithDriver_MapsToOk_WithoutDriverMapsToMissingDriver()
    {
        var fakeDataSource = new FakePnpDataSource(
            entities:
            [
                new RawPnpEntity("DEV-WITH-DRIVER", "Com Driver", null, "Net", null, [], []),
                new RawPnpEntity("DEV-NO-DRIVER", null, null, "Net", null, [], [])
            ],
            signedDrivers:
            [
                new RawSignedDriver("DEV-WITH-DRIVER", "1.0.0.0", null, "Vendor", "net.inf", true)
            ]);

        var scanner = new WmiHardwareScanner(fakeDataSource);

        IReadOnlyList<DeviceInventoryItem> items = await scanner.ScanAsync();

        DeviceInventoryItem withDriver = Assert.Single(items, i => i.Device.DeviceId == "DEV-WITH-DRIVER");
        DeviceInventoryItem noDriver = Assert.Single(items, i => i.Device.DeviceId == "DEV-NO-DRIVER");

        Assert.Equal(DeviceStatus.Ok, withDriver.Device.Status);
        Assert.Equal(DeviceStatus.MissingDriver, noDriver.Device.Status);
        Assert.Equal("DEV-NO-DRIVER", noDriver.Device.Name);
    }

    private sealed class FakePnpDataSource(
        IReadOnlyList<RawPnpEntity> entities,
        IReadOnlyList<RawSignedDriver> signedDrivers) : IPnpDataSource
    {
        public IReadOnlyList<RawPnpEntity> ReadEntities() => entities;
        public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() => signedDrivers;
    }
}
