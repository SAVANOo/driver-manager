namespace DriverManager.Core.Catalog;

/// <summary>
/// Política de isolamento do scraping do Microsoft Update Catalog: HTTPS em host
/// permitido, timeout próprio, limite de corpo e de paginação.
/// </summary>
public sealed record CatalogScrapingPolicy
{
    private static readonly string[] DefaultAllowedHosts =
    [
        "catalog.update.microsoft.com"
    ];

    public static CatalogScrapingPolicy Default { get; } = new();

    public IReadOnlyCollection<string> AllowedHosts { get; init; } = DefaultAllowedHosts;

    public Uri BaseUri { get; init; } = new("https://catalog.update.microsoft.com/");

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(15);

    public long MaxResponseBytes { get; init; } = 2L * 1024 * 1024;

    public int MaxSearchPages { get; init; } = 3;

    public int SearchPageSize { get; init; } = 10;

    public int MaxResultsPerQuery { get; init; } = 3;

    public bool IsHostAllowed(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (uri.Port != 443 || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        return AllowedHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
    }
}
