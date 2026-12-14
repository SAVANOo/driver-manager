using DriverManager.Core.Persistence;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the scan provider factory type.
/// </summary>
public static class ScanProviderFactory
{
    /// <summary>
    /// Executes the create operation.
    /// </summary>
    public static IReadOnlyList<IDriverCatalogProvider> Create(
        ScanSourceOptions options,
        IStateRepository repository,
        HttpMessageHandler? catalogHandler = null,
        CatalogScrapingPolicy? catalogPolicy = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(repository);

        var providers = new List<IDriverCatalogProvider>
        {
            new WuaCatalogProvider(options.OnlineWua, repository)
        };

        if (options.IncludeCatalog)
        {
            providers.Add(new MicrosoftUpdateCatalogProvider(repository, catalogHandler, catalogPolicy));
        }

        if (options.IncludeGames)
        {
            providers.Add(new WingetGameRuntimeProvider());
        }

        return providers;
    }
}
