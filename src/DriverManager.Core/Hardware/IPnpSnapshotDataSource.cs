namespace DriverManager.Core.Hardware;

/// <summary>
/// Defines the pnp snapshot data source contract.
/// </summary>
public interface IPnpSnapshotDataSource : IPnpDataSource
{
    /// <summary>
    /// Executes the read snapshot operation.
    /// </summary>
    PnpDataSourceSnapshot ReadSnapshot();
}
