using DriverManager.Core.Models;
using DriverManager.Core.Observability;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Caches the hardware inventory in memory for a configurable TTL. A second scan
/// within the TTL returns the cached inventory without re-enumerating PnP. The
/// cache can be invalidated explicitly (for example by a PnP device-change event)
/// or bypassed with <see cref="RefreshAsync"/>.
/// </summary>
public sealed class CachedHardwareScanner : ICachedHardwareScanner
{
    /// <summary>
    /// Holds the default ttl value.
    /// </summary>
    public static readonly TimeSpan DefaultTtl = TimeSpan.FromSeconds(60);

    private readonly IHardwareScanner _inner;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _cacheGate = new();

    private IReadOnlyList<DeviceInventoryItem>? _cached;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;
    private long _version;

    /// <summary>
    /// Initializes a new instance of <see cref="CachedHardwareScanner"/>.
    /// </summary>
    public CachedHardwareScanner(
        IHardwareScanner inner,
        TimeSpan? cacheTtl = null,
        TimeProvider? timeProvider = null)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        CacheTtl = cacheTtl ?? DefaultTtl;
        if (CacheTtl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(cacheTtl), "O TTL do cache deve ser positivo.");
        }

        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Gets or sets the cache ttl.
    /// </summary>
    public TimeSpan CacheTtl { get; }

    /// <summary>
    /// Executes the scan operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetCached(out IReadOnlyList<DeviceInventoryItem> cached))
        {
            return cached;
        }

        return await EnumerateAsync(forceRefresh: false, cancellationToken);
    }

    /// <summary>
    /// Executes the refresh operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DeviceInventoryItem>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        Invalidate();
        return await EnumerateAsync(forceRefresh: true, cancellationToken);
    }

    /// <summary>
    /// Executes the invalidate operation.
    /// </summary>
    public void Invalidate()
    {
        lock (_cacheGate)
        {
            _cached = null;
            _expiresAt = DateTimeOffset.MinValue;
            _version++;
        }
    }

    private bool TryGetCached(out IReadOnlyList<DeviceInventoryItem> cached)
    {
        lock (_cacheGate)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            if (_cached is not null && now < _expiresAt)
            {
                cached = _cached;
                return true;
            }
        }

        cached = Array.Empty<DeviceInventoryItem>();
        return false;
    }

    private async Task<IReadOnlyList<DeviceInventoryItem>> EnumerateAsync(
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh && TryGetCached(out IReadOnlyList<DeviceInventoryItem> cached))
            {
                return cached;
            }

            long versionBeforeScan;
            lock (_cacheGate)
            {
                versionBeforeScan = _version;
            }

            IReadOnlyList<DeviceInventoryItem> inventory = await _inner.ScanAsync(cancellationToken);

            lock (_cacheGate)
            {
                // Only cache the result if no invalidation (e.g. PnP event) happened during enumeration.
                if (_version == versionBeforeScan)
                {
                    _cached = inventory;
                    _expiresAt = _timeProvider.GetUtcNow() + CacheTtl;
                }
            }

            AppLog.Info(
                "hardware.cache.refresh",
                "Inventário PnP reenumerado e armazenado em cache.",
                new Dictionary<string, object?>
                {
                    ["devices"] = inventory.Count,
                    ["ttlSeconds"] = CacheTtl.TotalSeconds
                });

            return inventory;
        }
        finally
        {
            _gate.Release();
        }
    }
}
