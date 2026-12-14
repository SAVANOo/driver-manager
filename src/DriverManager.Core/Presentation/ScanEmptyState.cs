namespace DriverManager.Core.Presentation;

/// <summary>
/// Represents the scan empty state record.
/// </summary>
/// <param name="IsVisible">The is visible value.</param>
/// <param name="Title">The title value.</param>
/// <param name="Description">The description value.</param>
/// <summary>
/// Represents the scan empty state record.
/// </summary>
public sealed record ScanEmptyState(bool IsVisible, string Title, string Description);
