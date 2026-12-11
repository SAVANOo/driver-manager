using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Queries an external or local source for available driver packages or game runtimes.
/// </summary>
public interface IDriverCatalogProvider
{
    ProviderSource Source { get; }

    Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default);
}
