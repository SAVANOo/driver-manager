using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Represents the ignored update row record.
/// </summary>
/// <param name="Item">The item value.</param>
/// <param name="TargetKey">The target key value.</param>
/// <param name="ReasonText">The reason text value.</param>
/// <param name="CreatedAtText">The created at text value.</param>
/// <summary>
/// Represents the ignored update row record.
/// </summary>
public sealed record IgnoredUpdateRow(
    IgnoredUpdate Item,
    string TargetKey,
    string ReasonText,
    string CreatedAtText)
{
    /// <summary>
    /// Executes the from ignored operation.
    /// </summary>
    public static IgnoredUpdateRow FromIgnored(IgnoredUpdate item) =>
        new(
            Item: item,
            TargetKey: item.TargetKey,
            ReasonText: string.IsNullOrWhiteSpace(item.Reason) ? "-" : item.Reason,
            CreatedAtText: item.CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture));
}
