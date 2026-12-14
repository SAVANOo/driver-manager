using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using System.Diagnostics;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the scan progress record.
/// </summary>
/// <param name="Stage">The stage value.</param>
/// <param name="Percentage">The percentage value.</param>
/// <param name="DevicesScanned">The devices scanned value.</param>
/// <param name="TotalDevices">The total devices value.</param>
/// <summary>
/// Represents the scan progress record.
/// </summary>
public sealed record ScanProgress(
    string Stage,
    int Percentage,
    int DevicesScanned,
    int TotalDevices);
