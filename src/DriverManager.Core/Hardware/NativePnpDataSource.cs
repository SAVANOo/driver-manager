namespace DriverManager.Core.Hardware;

/// <summary>
/// Reads PnP entities and installed driver metadata using SetupAPI/CfgMgr32
/// instead of WMI, preserving the <see cref="IPnpDataSource"/> contract.
/// </summary>
public sealed class NativePnpDataSource : IPnpSnapshotDataSource
{
    private readonly INativePnpEnumerator _enumerator;

    /// <summary>
    /// Initializes a new instance of <see cref="NativePnpDataSource"/>.
    /// </summary>
    public NativePnpDataSource()
        : this(new SetupApiPnpEnumerator())
    {
    }

    internal NativePnpDataSource(INativePnpEnumerator enumerator)
    {
        _enumerator = enumerator ?? throw new ArgumentNullException(nameof(enumerator));
    }

    /// <summary>
    /// Executes the read entities operation.
    /// </summary>
    public IReadOnlyList<RawPnpEntity> ReadEntities() => ReadSnapshot().Entities;

    /// <summary>
    /// Executes the read signed drivers operation.
    /// </summary>
    public IReadOnlyList<RawSignedDriver> ReadSignedDrivers() => ReadSnapshot().SignedDrivers;

    /// <summary>
    /// Executes the read snapshot operation.
    /// </summary>
    public PnpDataSourceSnapshot ReadSnapshot() => _enumerator.ReadSnapshot();
}
