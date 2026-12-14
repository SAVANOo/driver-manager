namespace DriverManager.Core.Catalog;

/// <summary>
/// Raw projection of a Windows Update Agent driver update record.
/// </summary>
/// <param name="UpdateId">The update id value.</param>
/// <param name="Title">The title value.</param>
/// <param name="DriverManufacturer">The driver manufacturer value.</param>
/// <param name="DriverHardwareId">The driver hardware id value.</param>
/// <param name="DriverVerDate">The driver ver date value.</param>
/// <param name="DriverModel">The driver model value.</param>
/// <param name="DriverClass">The driver class value.</param>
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
    /// <summary>
    /// Executes the search pending drivers operation.
    /// </summary>
    IReadOnlyList<RawWuaDriverUpdate> SearchPendingDrivers(bool online);
}
