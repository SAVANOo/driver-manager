using System.Text;
using System.Text.Json;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Queries Microsoft Update Catalog by Hardware ID with SQLite caching and fault tolerance.
/// </summary>
public sealed class MicrosoftUpdateCatalogProvider : IDriverCatalogProvider
{
    private static readonly string[] PriorityClasses = ["Display", "Net", "MEDIA", "Bluetooth", "System", "SCSIAdapter"];
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);

    private readonly HttpMessageHandler? _handler;
    private readonly IStateRepository _repository;
    private readonly CatalogScrapingPolicy _policy;
    private readonly int _maxHardwareQueries;

    /// <summary>
    /// Initializes a new instance of <see cref="MicrosoftUpdateCatalogProvider"/>.
    /// </summary>
    public MicrosoftUpdateCatalogProvider(
        IStateRepository repository,
        HttpMessageHandler? handler = null,
        CatalogScrapingPolicy? policy = null,
        int maxHardwareQueries = 8)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _handler = handler;
        _policy = policy ?? CatalogScrapingPolicy.Default;
        _maxHardwareQueries = Math.Max(1, maxHardwareQueries);
    }

    /// <summary>
    /// Gets or sets the source.
    /// </summary>
    public ProviderSource Source => ProviderSource.MicrosoftUpdateCatalog;

    /// <summary>
    /// Executes the search operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default)
    {
        List<string> hardwareIdsToQuery = SelectPriorityHardwareIds(inventory, _maxHardwareQueries);
        if (hardwareIdsToQuery.Count == 0)
        {
            return Array.Empty<DriverPackage>();
        }

        using var httpClient = CreateHttpClient();
        var packages = new List<DriverPackage>();
        var seenPackageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string hwId in hardwareIdsToQuery)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<DriverPackage> found = await QueryHardwareIdAsync(httpClient, hwId, cancellationToken);
            foreach (DriverPackage pkg in found)
            {
                if (seenPackageIds.Add(pkg.PackageId))
                {
                    packages.Add(pkg);
                }
            }
        }

        return packages;
    }

    private HttpClient CreateHttpClient()
    {
        HttpMessageHandler handler = _handler ?? new HttpClientHandler { AllowAutoRedirect = false };
        return new HttpClient(handler, disposeHandler: _handler is null)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    private async Task<IReadOnlyList<DriverPackage>> QueryHardwareIdAsync(
        HttpClient httpClient,
        string hardwareId,
        CancellationToken cancellationToken)
    {
        string cacheKey = $"muc:{hardwareId}";
        DateTimeOffset now = DateTimeOffset.UtcNow;

        CatalogCacheEntry? cached = await _repository.GetValidCacheAsync(cacheKey, now, cancellationToken);
        if (cached is not null)
        {
            try
            {
                List<DriverPackage>? deserialized = JsonSerializer.Deserialize<List<DriverPackage>>(cached.PayloadJson);
                if (deserialized is not null)
                {
                    return deserialized;
                }
            }
            catch
            {
                // Ignore corrupted cache entry and query live.
            }
        }

        try
        {
            IReadOnlyList<CatalogSearchRow> rows = await FetchSearchRowsAsync(httpClient, hardwareId, cancellationToken);

            var result = new List<DriverPackage>();
            foreach (CatalogSearchRow row in rows.Take(Math.Max(1, _policy.MaxResultsPerQuery)))
            {
                string? downloadUrl = await TryResolveDownloadUrlAsync(httpClient, row.UpdateId, cancellationToken);

                result.Add(new DriverPackage(
                    PackageId: $"muc:{row.UpdateId}",
                    Source: ProviderSource.MicrosoftUpdateCatalog,
                    Title: row.Title,
                    Manufacturer: null,
                    MatchingHardwareIds: [hardwareId],
                    Version: row.Version,
                    ReleaseDate: row.LastUpdated,
                    DownloadUrl: downloadUrl,
                    ChecksumSha256: null,
                    SignatureStatus: SignatureStatus.Unknown,
                    IsWhql: true));
            }

            string json = JsonSerializer.Serialize(result);
            await _repository.SetCacheAsync(
                new CatalogCacheEntry(cacheKey, Source.ToString(), json, now, now.Add(CacheTtl)),
                cancellationToken);

            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Array.Empty<DriverPackage>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Array.Empty<DriverPackage>();
        }
    }

    private async Task<IReadOnlyList<CatalogSearchRow>> FetchSearchRowsAsync(
        HttpClient httpClient,
        string hardwareId,
        CancellationToken cancellationToken)
    {
        var allRows = new List<CatalogSearchRow>();
        int maxPages = Math.Max(1, _policy.MaxSearchPages);
        int pageSize = Math.Max(1, _policy.SearchPageSize);

        for (int page = 1; page <= maxPages; page++)
        {
            string query = $"q={Uri.EscapeDataString(hardwareId)}";
            if (page > 1)
            {
                query = $"{query}&page={page}";
            }

            Uri searchUri = BuildCatalogUri($"Search.aspx?{query}");
            string? html = await SendAndReadStringAsync(httpClient, HttpMethod.Get, searchUri, content: null, cancellationToken);
            if (html is null)
            {
                return Array.Empty<CatalogSearchRow>();
            }

            IReadOnlyList<CatalogSearchRow> pageRows = UpdateCatalogHtmlParser.ParseSearchResults(html);
            allRows.AddRange(pageRows);

            if (pageRows.Count < pageSize || allRows.Count >= _policy.MaxResultsPerQuery)
            {
                break;
            }
        }

        return allRows;
    }

    private async Task<string?> TryResolveDownloadUrlAsync(
        HttpClient httpClient,
        string updateId,
        CancellationToken cancellationToken)
    {
        try
        {
            string payload = JsonSerializer.Serialize(new[]
            {
                new { size = 0, languages = "", uidInfo = updateId, updateID = updateId }
            });

            using var content = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("updateIDs", payload)
            ]);

            Uri dialogUri = BuildCatalogUri("DownloadDialog.aspx");
            string? dialogHtml = await SendAndReadStringAsync(
                httpClient,
                HttpMethod.Post,
                dialogUri,
                content,
                cancellationToken);
            return dialogHtml is null ? null : UpdateCatalogHtmlParser.ParseDownloadUrl(dialogHtml);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> SendAndReadStringAsync(
        HttpClient httpClient,
        HttpMethod method,
        Uri requestUri,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_policy.RequestTimeout);

        using var request = new HttpRequestMessage(method, requestUri) { Content = content };
        using HttpResponseMessage response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            timeoutCts.Token);

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        return await ReadLimitedStringAsync(response, timeoutCts.Token);
    }

    private async Task<string?> ReadLimitedStringAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        long maxBytes = Math.Max(1, _policy.MaxResponseBytes);
        long? contentLength = response.Content.Headers.ContentLength;
        if (contentLength is > 0 && contentLength > maxBytes)
        {
            return null;
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var bufferStream = new MemoryStream();
        byte[] buffer = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (bufferStream.Length + read > maxBytes)
            {
                return null;
            }

            bufferStream.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(bufferStream.GetBuffer(), 0, checked((int)bufferStream.Length));
    }

    private Uri BuildCatalogUri(string relativePathAndQuery)
    {
        var uri = new Uri(_policy.BaseUri, relativePathAndQuery);
        if (!_policy.IsHostAllowed(uri))
        {
            throw new InvalidOperationException("Host do Microsoft Update Catalog não permitido.");
        }

        return uri;
    }

    private static List<string> SelectPriorityHardwareIds(
        IReadOnlyList<DeviceInventoryItem> inventory,
        int maxCount)
    {
        return inventory
            .Where(static item => item.Device.HardwareIds.Count > 0)
            .OrderByDescending(static item => item.Device.Status is DeviceStatus.MissingDriver or DeviceStatus.Faulty)
            .ThenByDescending(static item =>
                !string.IsNullOrWhiteSpace(item.Device.DeviceClass) &&
                PriorityClasses.Contains(item.Device.DeviceClass, StringComparer.OrdinalIgnoreCase))
            .Select(static item => item.Device.HardwareIds[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxCount)
            .ToList();
    }
}
