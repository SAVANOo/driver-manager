using DriverManager.Core.Models;

namespace DriverManager.Core.Hardware;

/// <summary>
/// Scans the host machine for Plug and Play devices and their currently installed drivers.
/// </summary>
public interface IHardwareScanner
{
    /// <summary>
    /// Executes the scan operation asynchronously.
    /// </summary>
    Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default);
}
