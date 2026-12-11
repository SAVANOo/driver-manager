namespace DriverManager.Core.Models;

/// <summary>
/// Pairs a discovered PnP device with its installed driver metadata, if any.
/// </summary>
public sealed record DeviceInventoryItem(
    Device Device,
    InstalledDriver? InstalledDriver);
