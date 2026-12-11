namespace DriverManager.Core.Models;

/// <summary>
/// Cached catalog lookup payload with expiration timestamp.
/// </summary>
public sealed record CatalogCacheEntry(
    string CacheKey,
    string ProviderSource,
    string PayloadJson,
    DateTimeOffset CachedAt,
    DateTimeOffset ExpiresAt);
