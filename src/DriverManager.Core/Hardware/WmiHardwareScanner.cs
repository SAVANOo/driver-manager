using DriverManager.Core.Models;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Scans PnP hardware and installed drivers by joining <see cref="IPnpDataSource"/> entities and signed driver records.
/// </summary>
public sealed class WmiHardwareScanner : IHardwareScanner
{
    private const uint ErrorCodeOk = 0;
    private const uint ErrorCodeDisabled = 22;
    private const uint ErrorCodeMissingDriver = 28;
    private const uint ErrorCodeDisconnected = 45;

    private readonly IPnpDataSource _dataSource;

    /// <summary>
    /// Initializes a new instance of <see cref="WmiHardwareScanner"/>.
    /// </summary>
    public WmiHardwareScanner()
        : this(new WmiPnpDataSource())
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="WmiHardwareScanner"/>.
    /// </summary>
    public WmiHardwareScanner(IPnpDataSource dataSource)
    {
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
    }

    /// <summary>
    /// Executes the scan operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        (IReadOnlyList<RawPnpEntity> entities, IReadOnlyList<RawSignedDriver> signedDrivers) =
            await ReadSourceAsync(cancellationToken);

        Dictionary<string, InstalledDriver> driversByDeviceId = BuildDriversByDeviceId(signedDrivers);
        List<DeviceInventoryItem> items = BuildItems(entities, driversByDeviceId, cancellationToken);

        items.Sort(static (left, right) => CompareItems(left, right));

        return items;
    }

    private async Task<(IReadOnlyList<RawPnpEntity> Entities, IReadOnlyList<RawSignedDriver> SignedDrivers)> ReadSourceAsync(
        CancellationToken cancellationToken)
    {
        if (_dataSource is IPnpSnapshotDataSource snapshotSource)
        {
            PnpDataSourceSnapshot snapshot = await Task.Run(snapshotSource.ReadSnapshot, cancellationToken);
            return (snapshot.Entities, snapshot.SignedDrivers);
        }

        Task<IReadOnlyList<RawPnpEntity>> entitiesTask = Task.Run(() => _dataSource.ReadEntities(), cancellationToken);
        Task<IReadOnlyList<RawSignedDriver>> driversTask = Task.Run(() => _dataSource.ReadSignedDrivers(), cancellationToken);

        await Task.WhenAll(entitiesTask, driversTask);

        return (entitiesTask.Result, driversTask.Result);
    }

    private static Dictionary<string, InstalledDriver> BuildDriversByDeviceId(IReadOnlyList<RawSignedDriver> signedDrivers)
    {
        var driversByDeviceId = new Dictionary<string, InstalledDriver>(StringComparer.OrdinalIgnoreCase);
        foreach (RawSignedDriver raw in signedDrivers)
        {
            if (string.IsNullOrWhiteSpace(raw.DeviceId) || driversByDeviceId.ContainsKey(raw.DeviceId))
            {
                continue;
            }

            driversByDeviceId[raw.DeviceId] = new InstalledDriver(
                DriverVersion: raw.DriverVersion,
                DriverDate: WmiDateParser.ParseDateOnly(raw.RawDriverDate),
                ProviderName: raw.DriverProviderName,
                InfName: raw.InfName,
                IsSigned: raw.IsSigned);
        }

        return driversByDeviceId;
    }

    private static List<DeviceInventoryItem> BuildItems(
        IReadOnlyList<RawPnpEntity> entities,
        IReadOnlyDictionary<string, InstalledDriver> driversByDeviceId,
        CancellationToken cancellationToken)
    {
        var items = new List<DeviceInventoryItem>(entities.Count);
        foreach (RawPnpEntity entity in entities)
        {
            cancellationToken.ThrowIfCancellationRequested();

            DeviceInventoryItem? item = CreateItem(entity, driversByDeviceId);
            if (item is not null)
            {
                items.Add(item);
            }
        }

        return items;
    }

    private static DeviceInventoryItem? CreateItem(
        RawPnpEntity entity,
        IReadOnlyDictionary<string, InstalledDriver> driversByDeviceId)
    {
        if (string.IsNullOrWhiteSpace(entity.DeviceId))
        {
            return null;
        }

        driversByDeviceId.TryGetValue(entity.DeviceId, out InstalledDriver? installedDriver);
        DeviceStatus status = MapStatus(entity.ConfigManagerErrorCode, installedDriver is not null);

        var device = new Device(
            DeviceId: entity.DeviceId,
            Name: string.IsNullOrWhiteSpace(entity.Name) ? entity.DeviceId : entity.Name,
            Manufacturer: entity.Manufacturer,
            DeviceClass: entity.PnpClass,
            HardwareIds: entity.HardwareIds ?? Array.Empty<string>(),
            CompatibleIds: entity.CompatibleIds ?? Array.Empty<string>(),
            Status: status,
            ConfigManagerErrorCode: entity.ConfigManagerErrorCode);

        return new DeviceInventoryItem(device, installedDriver);
    }

    private static int CompareItems(DeviceInventoryItem left, DeviceInventoryItem right)
    {
        int classCompare = CompareClass(left.Device.DeviceClass, right.Device.DeviceClass);
        if (classCompare != 0)
        {
            return classCompare;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left.Device.Name, right.Device.Name);
    }

    private static DeviceStatus MapStatus(uint? errorCode, bool hasInstalledDriver)
    {
        return errorCode switch
        {
            ErrorCodeOk => DeviceStatus.Ok,
            ErrorCodeMissingDriver => DeviceStatus.MissingDriver,
            ErrorCodeDisabled => DeviceStatus.Disabled,
            ErrorCodeDisconnected => DeviceStatus.Disconnected,
            null => hasInstalledDriver ? DeviceStatus.Ok : DeviceStatus.MissingDriver,
            _ => DeviceStatus.Faulty
        };
    }

    private static int CompareClass(string? left, string? right)
    {
        bool leftEmpty = string.IsNullOrWhiteSpace(left);
        bool rightEmpty = string.IsNullOrWhiteSpace(right);

        if (leftEmpty && rightEmpty)
        {
            return 0;
        }

        if (leftEmpty)
        {
            return 1;
        }

        if (rightEmpty)
        {
            return -1;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
}
