using DriverManager.Core.Models;

namespace DriverManager.Core.Export;

/// <summary>
/// Exporta inventário de hardware e histórico de operações para arquivos CSV/JSON.
/// </summary>
public interface IExportService
{
    /// <summary>
    /// Executes the export inventory operation asynchronously.
    /// </summary>
    Task<string> ExportInventoryAsync(
        IReadOnlyList<DeviceInventoryItem> items,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes the export history operation asynchronously.
    /// </summary>
    Task<string> ExportHistoryAsync(
        IReadOnlyList<UpdateHistoryEntry> entries,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default);
}
