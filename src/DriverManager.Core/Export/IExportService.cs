using DriverManager.Core.Models;

namespace DriverManager.Core.Export;

/// <summary>Tipo de dado exportável em CSV ou JSON.</summary>
public enum ExportDataType
{
    Inventory,
    History
}

/// <summary>Formato de arquivo de exportação.</summary>
public enum ExportFormat
{
    Csv,
    Json
}

/// <summary>
/// Exporta inventário de hardware e histórico de operações para arquivos CSV/JSON.
/// </summary>
public interface IExportService
{
    Task<string> ExportInventoryAsync(
        IReadOnlyList<DeviceInventoryItem> items,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default);

    Task<string> ExportHistoryAsync(
        IReadOnlyList<UpdateHistoryEntry> entries,
        ExportFormat format,
        string? outputPath = null,
        CancellationToken cancellationToken = default);
}
