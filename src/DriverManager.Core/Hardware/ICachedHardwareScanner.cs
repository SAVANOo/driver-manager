using DriverManager.Core.Models;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Hardware scanner with an in-memory inventory cache that can be invalidated
/// by TTL, explicit PnP event notification, or a forced refresh command.
/// </summary>
public interface ICachedHardwareScanner : IHardwareScanner
{
    /// <summary>
    /// Gets or sets the cache ttl.
    /// </summary>
    TimeSpan CacheTtl { get; }

    /// <summary>
    /// Executes the invalidate operation.
    /// </summary>
    void Invalidate();

    /// <summary>
    /// Executes the refresh operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<DeviceInventoryItem>> RefreshAsync(CancellationToken cancellationToken = default);
}
