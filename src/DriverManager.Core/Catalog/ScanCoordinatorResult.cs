using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using System.Diagnostics;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the scan coordinator result record.
/// </summary>
/// <param name="Inventory">The inventory value.</param>
/// <param name="Candidates">The candidates value.</param>
/// <param name="Timings">The timings value.</param>
/// <summary>
/// Represents the scan coordinator result record.
/// </summary>
public sealed record ScanCoordinatorResult(
    IReadOnlyList<DeviceInventoryItem> Inventory,
    IReadOnlyList<DriverCandidate> Candidates,
    ScanTimings? Timings = null);
