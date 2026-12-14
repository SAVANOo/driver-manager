using System.Text.Json;
using System.Text.RegularExpressions;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Catalog provider backed by Windows Update Agent (WUA).
/// </summary>
public sealed partial class WuaCatalogProvider : IDriverCatalogProvider
{
    /// <summary>
    /// Holds the default cache ttl value.
    /// </summary>
    public static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromHours(1);

    private readonly IWuaSearcher _searcher;
    private readonly bool _online;
    private readonly IStateRepository? _repository;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="WuaCatalogProvider"/>.
    /// </summary>
    public WuaCatalogProvider(bool online = false)
        : this(new ComWuaSearcher(), online, repository: null, cacheTtl: null, timeProvider: null, comTimeout: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="WuaCatalogProvider"/>.
    /// </summary>
    public WuaCatalogProvider(bool online, IStateRepository repository)
        : this(new ComWuaSearcher(), online, repository, cacheTtl: null, timeProvider: null, comTimeout: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="WuaCatalogProvider"/>.
    /// </summary>
    public WuaCatalogProvider(IWuaSearcher searcher, bool online = false)
        : this(searcher, online, repository: null, cacheTtl: null, timeProvider: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="WuaCatalogProvider"/>.
    /// </summary>
    public WuaCatalogProvider(
        IWuaSearcher searcher,
        bool online,
        IStateRepository? repository,
        TimeSpan? cacheTtl = null,
        TimeProvider? timeProvider = null,
        TimeSpan? comTimeout = null)
    {
        _searcher = searcher ?? throw new ArgumentNullException(nameof(searcher));
        _online = online;
        _repository = repository;
        CacheTtl = cacheTtl ?? DefaultCacheTtl;
        if (CacheTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(cacheTtl), "O TTL do cache deve ser positivo.");
        }

        ComTimeout = comTimeout ?? WuaComRunner.DefaultTimeout;
        if (ComTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(comTimeout), "O timeout da chamada WUA deve ser positivo.");
        }

        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Gets or sets the source.
    /// </summary>
    public ProviderSource Source => ProviderSource.WindowsUpdate;

    /// <summary>
    /// Gets or sets the is online.
    /// </summary>
    public bool IsOnline => _online;

    /// <summary>
    /// Gets or sets the cache ttl.
    /// </summary>
    public TimeSpan CacheTtl { get; }

    /// <summary>
    /// Gets or sets the com timeout.
    /// </summary>
    public TimeSpan ComTimeout { get; }

    /// <summary>
    /// Executes the search operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        string cacheKey = $"wua:pending:{(_online ? "online" : "offline")}";

        if (_repository is not null)
        {
            try
            {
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
                    catch (JsonException)
                    {
                        // Ignore corrupted cache entry and query live.
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Cache unavailability must not prevent the live WUA query.
            }
        }

        IReadOnlyList<RawWuaDriverUpdate> rawUpdates;
        try
        {
            rawUpdates = await WuaComRunner.RunAsync(
                () => _searcher.SearchPendingDrivers(_online),
                ComTimeout,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WuaComException ex)
        {
            AppLog.Warn(
                "wua.com",
                "Windows Update Agent indisponível; provedor ignorado sem interromper o scan.",
                new Dictionary<string, object?>
                {
                    ["errorCode"] = ex.ErrorCode.ToString(),
                    ["timeoutSeconds"] = ComTimeout.TotalSeconds
                });
            return Array.Empty<DriverPackage>();
        }

        var packages = new List<DriverPackage>(rawUpdates.Count);
        foreach (RawWuaDriverUpdate raw in rawUpdates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string[] hwIds = string.IsNullOrWhiteSpace(raw.DriverHardwareId)
                ? Array.Empty<string>()
                : [raw.DriverHardwareId.Trim()];

            DateOnly? releaseDate = raw.DriverVerDate.HasValue && raw.DriverVerDate.Value.Year > 1970
                ? DateOnly.FromDateTime(raw.DriverVerDate.Value)
                : null;

            string? version = ExtractVersionFromTitle(raw.Title);

            packages.Add(new DriverPackage(
                PackageId: $"wua:{raw.UpdateId}",
                Source: ProviderSource.WindowsUpdate,
                Title: raw.Title,
                Manufacturer: raw.DriverManufacturer,
                MatchingHardwareIds: hwIds,
                Version: version,
                ReleaseDate: releaseDate,
                DownloadUrl: null,
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: true));
        }

        if (_repository is not null)
        {
            try
            {
                string json = JsonSerializer.Serialize(packages);
                await _repository.SetCacheAsync(
                    new CatalogCacheEntry(cacheKey, Source.ToString(), json, now, now.Add(CacheTtl)),
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Cache write failures must not fail the scan.
            }
        }

        return packages;
    }

    private static string? ExtractVersionFromTitle(string title)
    {
        Match match = VersionRegex().Match(title);
        return match.Success ? match.Value : null;
    }

    [GeneratedRegex(@"\b\d+\.\d+\.\d+(?:\.\d+)?\b")]
    private static partial Regex VersionRegex();
}
