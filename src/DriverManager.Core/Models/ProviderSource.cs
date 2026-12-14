namespace DriverManager.Core.Models;

/// <summary>
/// Source provider of a discovered driver package or runtime.
/// </summary>
public enum ProviderSource
{
    /// <summary>
    /// Represents the windows update value.
    /// </summary>
    WindowsUpdate,
    /// <summary>
    /// Represents the microsoft update catalog value.
    /// </summary>
    MicrosoftUpdateCatalog,
    /// <summary>
    /// Represents the game runtime value.
    /// </summary>
    GameRuntime,
    /// <summary>
    /// Represents the local package value.
    /// </summary>
    LocalPackage
}
