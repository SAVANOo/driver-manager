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
