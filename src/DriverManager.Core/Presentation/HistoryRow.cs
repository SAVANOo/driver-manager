using System.Globalization;
using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Represents the history row record.
/// </summary>
/// <param name="Entry">The entry value.</param>
/// <param name="DateText">The date text value.</param>
/// <param name="PreviousVersionText">The previous version text value.</param>
/// <param name="NewVersionText">The new version text value.</param>
public sealed record HistoryRow(
    UpdateHistoryEntry Entry,
    string DateText,
    string PreviousVersionText,
    string NewVersionText)
{
    /// <summary>
    /// Rótulo legível do status da operação.
    /// </summary>
    public string StatusText => HistoryDetail.StatusLabel(Entry.Status);

    /// <summary>
    /// Executes the from entry operation.
    /// </summary>
    public static HistoryRow FromEntry(UpdateHistoryEntry entry) =>
        new(
            Entry: entry,
            DateText: entry.OperationDate.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture),
            PreviousVersionText: entry.PreviousVersion ?? "-",
            NewVersionText: entry.NewVersion ?? "-");
}
