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

    public static DownloadPolicy Default { get; } = new();

    public IReadOnlyCollection<string> AllowedHosts { get; init; } = DefaultAllowedHosts;

    public IReadOnlyCollection<string> AllowedHostSuffixes { get; init; } = DefaultAllowedSuffixes;

    public long MaxBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    public int MaxRedirects { get; init; } = 5;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromMinutes(10);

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
