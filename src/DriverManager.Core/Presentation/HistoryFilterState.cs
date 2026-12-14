using DriverManager.Core.Models;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Estado e regras de filtro do histórico de operações, independentes de WPF.
/// </summary>
public sealed class HistoryFilterState
{
    /// <summary>
    /// Busca textual por nome ou identificador do dispositivo.
    /// </summary>
    public string DeviceSearch { get; set; } = string.Empty;

    /// <summary>
    /// Filtro por status; <c>null</c> mostra todos.
    /// </summary>
    public OperationStatus? Status { get; set; }

    /// <summary>
    /// Filtra as linhas do histórico por dispositivo e status.
    /// </summary>
    public IReadOnlyList<HistoryRow> VisibleHistoryRows(IReadOnlyList<HistoryRow> allRows)
    {
        IEnumerable<HistoryRow> query = allRows;

        if (Status is { } status)
        {
            query = query.Where(row => row.Entry.Status == status);
        }

        string search = DeviceSearch.Trim();
        if (search.Length > 0)
        {
            query = query.Where(row =>
                row.Entry.DeviceName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.Entry.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }
}
