using DriverManager.Core.Models;

namespace DriverManager.Core.Export;

/// <summary>Tipo de dado exportável em CSV ou JSON.</summary>
public enum ExportDataType
{
    /// <summary>
    /// Represents the inventory value.
    /// </summary>
    Inventory,
    /// <summary>
    /// Represents the history value.
    /// </summary>
    History
}

/// <summary>Formato de arquivo de exportação.</summary>
public enum ExportFormat
{
    /// <summary>
    /// Represents the csv value.
    /// </summary>
    Csv,
    /// <summary>
    /// Represents the json value.
    /// </summary>
    Json
}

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
