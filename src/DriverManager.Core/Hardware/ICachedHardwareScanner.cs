using DriverManager.Core.Models;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Hardware scanner with an in-memory inventory cache that can be invalidated
/// by TTL, explicit PnP event notification, or a forced refresh command.
/// </summary>
public interface ICachedHardwareScanner : IHardwareScanner
{
    TimeSpan CacheTtl { get; }

    void Invalidate();

    Task<IReadOnlyList<DeviceInventoryItem>> RefreshAsync(CancellationToken cancellationToken = default);
}
