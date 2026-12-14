namespace DriverManager.Core.Models;

/// <summary>
/// Represents an ignored device, hardware ID, or package excluded from scan recommendations.
/// </summary>
/// <param name="Id">The id value.</param>
/// <param name="TargetKey">The target key value.</param>
/// <param name="Reason">The reason value.</param>
/// <param name="CreatedAt">The created at value.</param>
public sealed record IgnoredUpdate(
    long Id,
    string TargetKey,
    string? Reason,
    DateTimeOffset CreatedAt);
