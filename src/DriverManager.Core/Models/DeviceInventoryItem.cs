namespace DriverManager.Core.Models;

/// <summary>
/// Pairs a discovered PnP device with its installed driver metadata, if any.
/// </summary>
/// <param name="Device">The device value.</param>
/// <param name="InstalledDriver">The installed driver value.</param>
public sealed record DeviceInventoryItem(
    Device Device,
    InstalledDriver? InstalledDriver);
