namespace DriverManager.Core.Models;

/// <summary>
/// Pairs an available package with its target device (if hardware) and computed ranking.
/// </summary>
public sealed record DriverCandidate(
    DeviceInventoryItem? InventoryItem,
    DriverPackage Package,
    UpdateClassification Classification,
    int RankScore,
    string MatchReason);
