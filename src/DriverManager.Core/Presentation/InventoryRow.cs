using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Represents the inventory row record.
/// </summary>
/// <param name="Item">The item value.</param>
/// <param name="Name">The name value.</param>
/// <param name="DeviceClass">The device class value.</param>
/// <param name="Version">The version value.</param>
/// <param name="InfName">The inf name value.</param>
/// <param name="StatusText">The status text value.</param>
/// <param name="IsHealthy">The is healthy value.</param>
/// <summary>
/// Represents the inventory row record.
/// </summary>
public sealed record InventoryRow(
    DeviceInventoryItem Item,
    string Name,
    string DeviceClass,
    string Version,
    string InfName,
    string StatusText,
    bool IsHealthy)
{
    /// <summary>
    /// Gets or sets the subtitle.
    /// </summary>
    public string Subtitle => $"{DeviceClass} · {Version} · {InfName}";

    /// <summary>
    /// Executes the from item operation.
    /// </summary>
    public static InventoryRow FromItem(DeviceInventoryItem item)
    {
        return new InventoryRow(
            Item: item,
            Name: item.Device.Name,
            DeviceClass: item.Device.DeviceClass ?? "-",
            Version: item.InstalledDriver?.DriverVersion ?? "-",
            InfName: item.InstalledDriver?.InfName ?? "-",
            StatusText: item.Device.Status.ToString(),
            IsHealthy: item.Device.Status == DeviceStatus.Ok);
    }
}
