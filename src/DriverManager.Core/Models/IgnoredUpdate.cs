namespace DriverManager.Core.Models;

/// <summary>
/// Represents an ignored device, hardware ID, or package excluded from scan recommendations.
/// </summary>
public sealed record IgnoredUpdate(
    long Id,
    string TargetKey,
    string? Reason,
    DateTimeOffset CreatedAt);
