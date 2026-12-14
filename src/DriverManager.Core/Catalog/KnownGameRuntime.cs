namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the known game runtime record.
/// </summary>
/// <param name="WingetId">The winget id value.</param>
/// <param name="DisplayName">The display name value.</param>
/// <param name="Publisher">The publisher value.</param>
/// <param name="IsOptional">The is optional value.</param>
/// <summary>
/// Represents the known game runtime record.
/// </summary>
public sealed record KnownGameRuntime(
    string WingetId,
    string DisplayName,
    string Publisher,
    bool IsOptional = false);
