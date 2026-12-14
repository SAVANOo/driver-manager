namespace DriverManager.Core.Models;

/// <summary>
/// Strategy used to rank competing driver candidates.
/// </summary>
public enum RankingPolicy
{
    /// <summary>
    /// Represents the stability first value.
    /// </summary>
    StabilityFirst,
    /// <summary>
    /// Represents the latest first value.
    /// </summary>
    LatestFirst
}
