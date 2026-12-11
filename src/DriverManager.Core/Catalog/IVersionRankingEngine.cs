using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Matches discovered packages against device inventory, filters ignored keys, classifies and ranks candidates.
/// </summary>
public interface IVersionRankingEngine
{
    IReadOnlyList<DriverCandidate> Evaluate(
        IReadOnlyList<DeviceInventoryItem> inventory,
        IReadOnlyList<DriverPackage> packages,
        IReadOnlySet<string> ignoredKeys,
        RankingPolicy policy);
}
