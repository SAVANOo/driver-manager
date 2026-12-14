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

    /// <summary>
    /// Gets or sets the default.
    /// </summary>
    public static CatalogScrapingPolicy Default { get; } = new();

    /// <summary>
    /// Gets or sets the allowed hosts.
    /// </summary>
    public IReadOnlyCollection<string> AllowedHosts { get; init; } = DefaultAllowedHosts;

    /// <summary>
    /// Gets or sets the base uri.
    /// </summary>
    public Uri BaseUri { get; init; } = new("https://catalog.update.microsoft.com/");

    /// <summary>
    /// Gets or sets the request timeout.
    /// </summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Gets or sets the max response bytes.
    /// </summary>
    public long MaxResponseBytes { get; init; } = 2L * 1024 * 1024;

    /// <summary>
    /// Gets or sets the max search pages.
    /// </summary>
    public int MaxSearchPages { get; init; } = 3;

    /// <summary>
    /// Gets or sets the search page size.
    /// </summary>
    public int SearchPageSize { get; init; } = 10;

    /// <summary>
    /// Gets or sets the max results per query.
    /// </summary>
    public int MaxResultsPerQuery { get; init; } = 3;

    /// <summary>
    /// Executes the is host allowed operation.
    /// </summary>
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
