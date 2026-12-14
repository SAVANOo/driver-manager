namespace DriverManager.Core.Installation;

/// <summary>
/// Política de segurança aplicada a downloads de pacotes: apenas HTTPS, hosts
/// permitidos, limite de bytes e limite de redirecionamentos.
/// </summary>
public sealed record DownloadPolicy
{
    private static readonly string[] DefaultAllowedHosts =
    [
        "catalog.update.microsoft.com",
        "download.windowsupdate.com",
        "download.microsoft.com"
    ];

    private static readonly string[] DefaultAllowedSuffixes =
    [
        ".microsoft.com",
        ".windowsupdate.com"
    ];

    /// <summary>
    /// Gets or sets the default.
    /// </summary>
    public static DownloadPolicy Default { get; } = new();

    /// <summary>
    /// Gets or sets the allowed hosts.
    /// </summary>
    public IReadOnlyCollection<string> AllowedHosts { get; init; } = DefaultAllowedHosts;

    /// <summary>
    /// Gets or sets the allowed host suffixes.
    /// </summary>
    public IReadOnlyCollection<string> AllowedHostSuffixes { get; init; } = DefaultAllowedSuffixes;

    /// <summary>
    /// Gets or sets the max bytes.
    /// </summary>
    public long MaxBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// Gets or sets the max redirects.
    /// </summary>
    public int MaxRedirects { get; init; } = 5;

    /// <summary>
    /// Gets or sets the request timeout.
    /// </summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Executes the is host allowed operation.
    /// </summary>
    public bool IsHostAllowed(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        if (AllowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        return AllowedHostSuffixes.Any(suffix =>
            host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
            host.Length > suffix.Length);
    }

    /// <summary>
    /// Executes the is allowed content type operation.
    /// </summary>
    public static bool IsAllowedContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            // Alguns CDNs oficiais respondem sem Content-Type explícito.
            return true;
        }

        return contentType.StartsWith("application/octet-stream", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/x-cab-compressed", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/vnd.ms-cab-compressed", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/zip", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/x-zip-compressed", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("application/x-msdownload", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("binary/octet-stream", StringComparison.OrdinalIgnoreCase);
    }
}
