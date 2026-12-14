using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Queries an external or local source for available driver packages or game runtimes.
/// </summary>
public interface IDriverCatalogProvider
{
    /// <summary>
    /// Gets or sets the source.
    /// </summary>
    ProviderSource Source { get; }

    /// <summary>
    /// Executes the search operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default);
}
