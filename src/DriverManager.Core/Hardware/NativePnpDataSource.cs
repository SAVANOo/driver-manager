namespace DriverManager.Core.Hardware;

/// <summary>
/// Reads PnP entities and installed driver metadata using SetupAPI/CfgMgr32
/// instead of WMI, preserving the <see cref="IPnpDataSource"/> contract.
/// </summary>
public sealed class NativePnpDataSource : IPnpSnapshotDataSource
{
    private readonly INativePnpEnumerator _enumerator;

    public NativePnpDataSource()
        : this(new SetupApiPnpEnumerator())
    {
    }

    internal NativePnpDataSource(INativePnpEnumerator enumerator)
    {
        _enumerator = enumerator ?? throw new ArgumentNullException(nameof(enumerator));
    }

    public IReadOnlyList<RawPnpEntity> ReadEntities() => ReadSnapshot().Entities;

    public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() => ReadSnapshot().SignedDrivers;

    public PnpDataSourceSnapshot ReadSnapshot() => _enumerator.ReadSnapshot();
}
