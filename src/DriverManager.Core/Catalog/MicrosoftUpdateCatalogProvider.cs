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

    private readonly HttpClient _httpClient;
    private readonly IStateRepository _repository;
    private readonly int _maxHardwareQueries;

    public MicrosoftUpdateCatalogProvider(
        HttpClient httpClient,
        IStateRepository repository,
        int maxHardwareQueries = 8)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _maxHardwareQueries = Math.Max(1, maxHardwareQueries);
    }

    public ProviderSource Source => ProviderSource.MicrosoftUpdateCatalog;

    public async Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default)
    {
        List<string> hardwareIdsToQuery = SelectPriorityHardwareIds(inventory, _maxHardwareQueries);
        if (hardwareIdsToQuery.Count == 0)
        {
            return Array.Empty<DriverPackage>();
        }

        var packages = new List<DriverPackage>();
        var seenPackageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string hwId in hardwareIdsToQuery)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<DriverPackage> found = await QueryHardwareIdAsync(hwId, cancellationToken);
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

    private async Task<IReadOnlyList<DriverPackage>> QueryHardwareIdAsync(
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
            string searchUrl = $"https://www.catalog.update.microsoft.com/Search.aspx?q={Uri.EscapeDataString(hardwareId)}";
            using HttpResponseMessage response = await _httpClient.GetAsync(searchUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<DriverPackage>();
            }

            string html = await response.Content.ReadAsStringAsync(cancellationToken);
            IReadOnlyList<CatalogSearchRow> rows = UpdateCatalogHtmlParser.ParseSearchResults(html);

            var result = new List<DriverPackage>();
            foreach (CatalogSearchRow row in rows.Take(3))
            {
                string? downloadUrl = await TryResolveDownloadUrlAsync(row.UpdateId, cancellationToken);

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
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Array.Empty<DriverPackage>();
        }
    }

    private async Task<string?> TryResolveDownloadUrlAsync(string updateId, CancellationToken cancellationToken)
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

            using HttpResponseMessage response = await _httpClient.PostAsync(
                "https://www.catalog.update.microsoft.com/DownloadDialog.aspx",
                content,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string dialogHtml = await response.Content.ReadAsStringAsync(cancellationToken);
            return UpdateCatalogHtmlParser.ParseDownloadUrl(dialogHtml);
        }
        catch
        {
            return null;
        }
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
