namespace DriverManager.Core.Catalog;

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
