namespace DriverManager.Core.Models;

/// <summary>
/// Cached catalog lookup payload with expiration timestamp.
/// </summary>
/// <param name="CacheKey">The cache key value.</param>
/// <param name="ProviderSource">The provider source value.</param>
/// <param name="PayloadJson">The payload json value.</param>
/// <param name="CachedAt">The cached at value.</param>
/// <param name="ExpiresAt">The expires at value.</param>
public sealed record CatalogCacheEntry(
    string CacheKey,
    string ProviderSource,
    string PayloadJson,
    DateTimeOffset CachedAt,
    DateTimeOffset ExpiresAt);
