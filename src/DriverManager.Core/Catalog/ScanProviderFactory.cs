using System.Net.Http;
using DriverManager.Core.Persistence;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Seleção de fontes de catálogo compartilhada entre CLI e Desktop, evitando que
/// cada host decida (e divirja) sobre quais provedores consultar.
/// </summary>
public sealed record ScanSourceOptions(
    bool OnlineWua = false,
    bool IncludeCatalog = false,
    bool IncludeGames = true);

public static class ScanProviderFactory
{
    public static IReadOnlyList<IDriverCatalogProvider> Create(
        ScanSourceOptions options,
        HttpClient httpClient,
        IStateRepository repository)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(repository);

        var providers = new List<IDriverCatalogProvider>
        {
            new WuaCatalogProvider(online: options.OnlineWua)
        };

        if (options.IncludeCatalog)
        {
            providers.Add(new MicrosoftUpdateCatalogProvider(httpClient, repository));
        }

        if (options.IncludeGames)
        {
            providers.Add(new WingetGameRuntimeProvider());
        }

        return providers;
    }
}
