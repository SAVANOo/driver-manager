namespace DriverManager.Core.Catalog;

public sealed record KnownGameRuntime(
    string WingetId,
    string DisplayName,
    string Publisher);

/// <summary>
/// Curated list of essential Windows game runtimes and redistributables available via official Winget sources.
/// </summary>
public static class GameRuntimeCatalog
{
    public static IReadOnlyList<KnownGameRuntime> EssentialRuntimes { get; } =
    [
        new("Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 Redistributable (x64)", "Microsoft"),
        new("Microsoft.VCRedist.2015+.x86", "Visual C++ 2015-2022 Redistributable (x86)", "Microsoft"),
        new("Microsoft.DirectX", "DirectX End-User Runtime", "Microsoft"),
        new("Microsoft.DotNet.DesktopRuntime.8", ".NET Desktop Runtime 8", "Microsoft"),
        new("Microsoft.DotNet.DesktopRuntime.9", ".NET Desktop Runtime 9", "Microsoft"),
        new("Nvidia.PhysX", "NVIDIA PhysX System Software", "NVIDIA")
    ];
}
