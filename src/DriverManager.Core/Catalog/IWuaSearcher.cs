namespace DriverManager.Core.Catalog;

/// <summary>
/// Raw projection of a Windows Update Agent driver update record.
/// </summary>
public sealed record RawWuaDriverUpdate(
    string UpdateId,
    string Title,
    string? DriverManufacturer,
    string? DriverHardwareId,
    DateTime? DriverVerDate,
    string? DriverModel,
    string? DriverClass);

/// <summary>
/// Abstraction over Windows Update Agent COM session for testability.
/// </summary>
public interface IWuaSearcher
{
    IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online);
}
