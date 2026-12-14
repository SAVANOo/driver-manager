namespace DriverManager.Core.Presentation;

/// <summary>
/// Estado e regras de apresentação do scanner/inventário, independentes de WPF.
/// Concentra filtros, contagens, empty state e tooltips para serem testados
/// sem instanciar janelas.
/// </summary>
public sealed class ScanFilterState
{
    private readonly IStringProvider _strings;

    /// <summary>
    /// Initializes a new instance of <see cref="ScanFilterState"/>.
    /// </summary>
    public ScanFilterState(IStringProvider? strings = null)
    {
        _strings = strings ?? KeyStringProvider.Instance;
    }

    /// <summary>
    /// Gets or sets the filter.
    /// </summary>
    public ScanFilterKind Filter { get; set; } = ScanFilterKind.All;

    /// <summary>
    /// Gets or sets the inventory search.
    /// </summary>
    public string InventorySearch { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the faulty only.
    /// </summary>
    public bool FaultyOnly { get; set; }

    /// <summary>
    /// Executes the visible scan rows operation.
    /// </summary>
    public IReadOnlyList<ScanCandidateRow> VisibleScanRows(IReadOnlyList<ScanCandidateRow> allRows) =>
        Filter switch
        {
            ScanFilterKind.Drivers => allRows.Where(static r => !r.IsGameRuntime).ToList(),
            ScanFilterKind.Games => allRows.Where(static r => r.IsGameRuntime).ToList(),
            ScanFilterKind.Essential => allRows.Where(static r => !r.IsOptional).ToList(),
            ScanFilterKind.Optional => allRows.Where(static r => r.IsOptional).ToList(),
            _ => allRows
        };

    /// <summary>
    /// Executes the visible inventory rows operation.
    /// </summary>
    public IReadOnlyList<InventoryRow> VisibleInventoryRows(IReadOnlyList<InventoryRow> allRows)
    {
        IEnumerable<InventoryRow> query = allRows;

        if (FaultyOnly)
        {
            query = query.Where(static r => !r.IsHealthy);
        }

        string search = InventorySearch.Trim();
        if (search.Length > 0)
        {
            query = query.Where(row =>
                row.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.DeviceClass.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.Item.Device.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.Item.Device.HardwareIds.Any(id => id.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        return query.ToList();
    }

    /// <summary>
    /// Executes the count for update all operation.
    /// </summary>
    public static int CountForUpdateAll(IReadOnlyList<ScanCandidateRow> allRows, bool includeOptional) =>
        includeOptional ? allRows.Count : allRows.Count(static r => !r.IsOptional);

    /// <summary>
    /// Executes the build empty state operation.
    /// </summary>
    public ScanEmptyState BuildEmptyState(
        int filteredCount,
        int totalRows,
        bool isScanning)
    {
        if (filteredCount > 0)
        {
            return new ScanEmptyState(false, string.Empty, string.Empty);
        }

        if (isScanning)
        {
            return new ScanEmptyState(
                true,
                _strings.Text("EmptyScanningTitle"),
                _strings.Text("EmptyScanningDescription"));
        }

        return totalRows == 0
            ? new ScanEmptyState(true, _strings.Text("EmptyUpToDateTitle"), _strings.Text("EmptyUpToDateDescription"))
            : new ScanEmptyState(true, _strings.Text("EmptyFilteredTitle"), _strings.Text("EmptyFilteredDescription"));
    }

    /// <summary>
    /// Executes the build update all tooltip operation.
    /// </summary>
    public string BuildUpdateAllTooltip(
        int updateAllCount,
        int totalRows,
        bool isScanning,
        bool isAdministrator)
    {
        if (isScanning)
        {
            return _strings.Text("TooltipScanInProgress");
        }

        if (updateAllCount == 0)
        {
            return totalRows > 0
                ? _strings.Text("TooltipOnlyOptional")
                : _strings.Text("TooltipNothingToInstall");
        }

        return !isAdministrator
            ? _strings.FormatText("TooltipNeedsElevation", updateAllCount)
            : _strings.FormatText("TooltipWillInstall", updateAllCount);
    }
}
