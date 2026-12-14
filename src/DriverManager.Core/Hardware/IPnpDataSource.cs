namespace DriverManager.Core.Hardware;

/// <summary>
/// Abstraction over the underlying Windows PnP data source to allow deterministic unit testing.
/// </summary>
public interface IPnpDataSource
{
    /// <summary>
    /// Executes the read entities operation.
    /// </summary>
    IReadOnlyList<RawPnpEntity> ReadEntities();
    /// <summary>
    /// Executes the read signed drivers operation.
    /// </summary>
    IReadOnlyList<RawSignedDriver> ReadSignedDrivers();
}
