namespace DriverManager.Core.Hardware;

/// <summary>
/// Optional extension for data sources that can return entities and signed
/// drivers from a single native enumeration pass.
/// </summary>
/// <param name="Entities">The entities value.</param>
/// <param name="SignedDrivers">The signed drivers value.</param>
public sealed record PnpDataSourceSnapshot(
    IReadOnlyList<RawPnpEntity> Entities,
    IReadOnlyList<RawSignedDriver> SignedDrivers);
