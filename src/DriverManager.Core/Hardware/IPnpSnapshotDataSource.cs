namespace DriverManager.Core.Hardware;

/// <summary>
/// Optional extension for data sources that can return entities and signed
/// drivers from a single native enumeration pass.
/// </summary>
public sealed record PnpDataSourceSnapshot(
    IReadOnlyList<RawPnpEntity> Entities,
    IReadOnlyList<RawSignedDriver> SignedDrivers);

public interface IPnpSnapshotDataSource : IPnpDataSource
{
    PnpDataSourceSnapshot ReadSnapshot();
}
