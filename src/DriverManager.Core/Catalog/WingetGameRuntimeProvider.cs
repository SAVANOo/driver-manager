using System.Text.RegularExpressions;
using DriverManager.Core.Models;
using DriverManager.Core.System;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Discovers missing or outdated game runtimes using the Windows Package Manager (winget).
/// </summary>
public sealed partial class WingetGameRuntimeProvider : IDriverCatalogProvider
{
    private readonly IProcessRunner _processRunner;
    private readonly Func<string?> _wingetPathResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="WingetGameRuntimeProvider"/>.
    /// </summary>
    public WingetGameRuntimeProvider()
        : this(new SystemProcessRunner(), ResolveDefaultWingetPath)
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="WingetGameRuntimeProvider"/>.
    /// </summary>
    public WingetGameRuntimeProvider(IProcessRunner processRunner, Func<string?>? wingetPathResolver = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _wingetPathResolver = wingetPathResolver ?? ResolveDefaultWingetPath;
    }

    /// <summary>
    /// Gets or sets the source.
    /// </summary>
    public ProviderSource Source => ProviderSource.GameRuntime;

    /// <summary>
    /// Executes the search operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default)
    {
        string? wingetPath = _wingetPathResolver();
        if (string.IsNullOrWhiteSpace(wingetPath))
        {
            return Array.Empty<DriverPackage>();
        }

        ProcessExecutionResult result;
        try
        {
            result = await _processRunner.RunAsync(
                wingetPath,
                "list --accept-source-agreements --disable-interactivity",
                TimeSpan.FromSeconds(30),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Array.Empty<DriverPackage>();
        }

        if (!result.Succeeded && string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return Array.Empty<DriverPackage>();
        }

        Dictionary<string, WingetInstalledEntry> installed = ParseWingetListOutput(result.StandardOutput);
        var packages = new List<DriverPackage>();

        foreach (KnownGameRuntime runtime in GameRuntimeCatalog.EssentialRuntimes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!installed.TryGetValue(runtime.WingetId, out WingetInstalledEntry? entry))
            {
                packages.Add(CreatePackage(runtime, version: "Latest (Not Installed)", isUpgrade: false));
                continue;
            }

            if (!string.IsNullOrWhiteSpace(entry.AvailableVersion))
            {
                packages.Add(CreatePackage(runtime, version: entry.AvailableVersion, isUpgrade: true));
            }
        }

        return packages;
    }

    internal static Dictionary<string, WingetInstalledEntry> ParseWingetListOutput(string output)
    {
        var map = new Dictionary<string, WingetInstalledEntry>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(output))
        {
            return map;
        }

        string[] lines = output.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('-') || line.StartsWith("Nome", StringComparison.OrdinalIgnoreCase) || line.StartsWith("Name", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (KnownGameRuntime runtime in GameRuntimeCatalog.EssentialRuntimes)
            {
                int idIndex = line.IndexOf(runtime.WingetId, StringComparison.OrdinalIgnoreCase);
                if (idIndex < 0)
                {
                    continue;
                }

                string tail = line[(idIndex + runtime.WingetId.Length)..].Trim();
                string[] tokens = WhitespaceSplitRegex().Split(tail);

                string? installedVersion = tokens.Length >= 1 && LooksLikeVersion(tokens[0]) ? tokens[0] : null;
                string? availableVersion = tokens.Length >= 2 && LooksLikeVersion(tokens[1]) ? tokens[1] : null;

                map[runtime.WingetId] = new WingetInstalledEntry(runtime.WingetId, installedVersion, availableVersion);
                break;
            }
        }

        return map;
    }

    private static bool LooksLikeVersion(string token) =>
        token.Any(char.IsDigit) &&
        !token.Equals("winget", StringComparison.OrdinalIgnoreCase) &&
        !token.Equals("msstore", StringComparison.OrdinalIgnoreCase);

    private static DriverPackage CreatePackage(KnownGameRuntime runtime, string version, bool isUpgrade)
    {
        string verb = isUpgrade ? "upgrade" : "install";
        return new DriverPackage(
            PackageId: $"winget:{runtime.WingetId}",
            Source: ProviderSource.GameRuntime,
            Title: isUpgrade ? $"{runtime.DisplayName} (Atualização)" : $"{runtime.DisplayName} (Ausente)",
            Manufacturer: runtime.Publisher,
            MatchingHardwareIds: Array.Empty<string>(),
            Version: version,
            ReleaseDate: null,
            DownloadUrl: null,
            ChecksumSha256: null,
            SignatureStatus: SignatureStatus.Valid,
            IsWhql: false,
            InstallCommand: $"winget.exe {verb} --id {runtime.WingetId} --exact --silent --accept-package-agreements --accept-source-agreements",
            IsOptional: runtime.IsOptional);
    }

    private static string? ResolveDefaultWingetPath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string candidate = Path.Combine(localAppData, "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(candidate) ? candidate : "winget.exe";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceSplitRegex();

    internal sealed record WingetInstalledEntry(
        string Id,
        string? InstalledVersion,
        string? AvailableVersion);
}
