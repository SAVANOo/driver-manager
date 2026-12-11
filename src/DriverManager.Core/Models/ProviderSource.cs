namespace DriverManager.Core.Models;

/// <summary>
/// Source provider of a discovered driver package or runtime.
/// </summary>
public enum ProviderSource
{
    WindowsUpdate,
    MicrosoftUpdateCatalog,
    GameRuntime,
    LocalPackage
}
