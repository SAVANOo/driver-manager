namespace DriverManager.Core.Models;

/// <summary>
/// Strategy used to rank competing driver candidates.
/// </summary>
public enum RankingPolicy
{
    StabilityFirst,
    LatestFirst
}
