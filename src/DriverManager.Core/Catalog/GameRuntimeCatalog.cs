namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the known game runtime record.
/// </summary>
/// <param name="WingetId">The winget id value.</param>
/// <param name="DisplayName">The display name value.</param>
/// <param name="Publisher">The publisher value.</param>
/// <param name="IsOptional">The is optional value.</param>
/// <summary>
/// Represents the known game runtime record.
/// </summary>
public sealed record KnownGameRuntime(
    string WingetId,
    string DisplayName,
    string Publisher,
    bool IsOptional = false);

/// <summary>
/// Curated list of essential and optional Windows game runtimes available via official Winget sources.
/// </summary>
public static class GameRuntimeCatalog
{
    /// <summary>
    /// Gets or sets the essential runtimes.
    /// </summary>
    public static IReadOnlyList<KnownGameRuntime> EssentialRuntimes { get; } =
    [
        new("Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable (x64)", "Microsoft", IsOptional: false),
        new("Microsoft.VCRedist.2015+.x86", "Visual C++ 2015-2022 Redistributable (x86)", "Microsoft", IsOptional: false),
        new("Microsoft.DirectX", "DirectX End-User Runtime", "Microsoft", IsOptional: false),
        new("Microsoft.DotNet.DesktopRuntime.8", ".NET Desktop Runtime 8", "Microsoft", IsOptional: true),
        new("Microsoft.DotNet.DesktopRuntime.9", ".NET Desktop Runtime 9", "Microsoft", IsOptional: true),
        new("Nvidia.PhysX", "NVIDIA PhysX System Software", "NVIDIA", IsOptional: true)
    ];
}
