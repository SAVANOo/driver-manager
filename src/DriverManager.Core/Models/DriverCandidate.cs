namespace DriverManager.Core.Models;

/// <summary>
/// Pairs an available package with its target device (if hardware) and computed ranking.
/// </summary>
/// <param name="InventoryItem">The inventory item value.</param>
/// <param name="Package">The package value.</param>
/// <param name="Classification">The classification value.</param>
/// <param name="RankScore">The rank score value.</param>
/// <param name="MatchReason">The match reason value.</param>
public sealed record DriverCandidate(
    DeviceInventoryItem? InventoryItem,
    DriverPackage Package,
    UpdateClassification Classification,
    int RankScore,
    string MatchReason);
