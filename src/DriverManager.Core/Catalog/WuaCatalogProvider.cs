using System.Text.RegularExpressions;
using DriverManager.Core.Models;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Catalog provider backed by Windows Update Agent (WUA).
/// </summary>
public sealed partial class WuaCatalogProvider : IDriverCatalogProvider
{
    private readonly IWuaSearcher _searcher;
    private readonly bool _online;

    public WuaCatalogProvider(bool online = false)
        : this(new ComWuaSearcher(), online)
    {
    }

    public WuaCatalogProvider(IWuaSearcher searcher, bool online = false)
    {
        _searcher = searcher ?? throw new ArgumentNullException(nameof(searcher));
        _online = online;
    }

    public ProviderSource Source => ProviderSource.WindowsUpdate;

    public bool IsOnline => _online;

    public Task<IReadOnlyList<DriverPackage>> SearchAsync(
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<DriverPackage>>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<RawWuaDriverUpdate> rawUpdates;
            try
            {
                rawUpdates = _searcher.SearchPendingDrivers(_online);
            }
            catch
            {
                return Array.Empty<DriverPackage>();
            }

            var packages = new List<DriverPackage>(rawUpdates.Count);
            foreach (RawWuaDriverUpdate raw in rawUpdates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string[] hwIds = string.IsNullOrWhiteSpace(raw.DriverHardwareId)
                    ? Array.Empty<string>()
                    : [raw.DriverHardwareId.Trim()];

                DateOnly? releaseDate = raw.DriverVerDate.HasValue && raw.DriverVerDate.Value.Year > 1970
                    ? DateOnly.FromDateTime(raw.DriverVerDate.Value)
                    : null;

                string? version = ExtractVersionFromTitle(raw.Title);

                packages.Add(new DriverPackage(
                    PackageId: $"wua:{raw.UpdateId}",
                    Source: ProviderSource.WindowsUpdate,
                    Title: raw.Title,
                    Manufacturer: raw.DriverManufacturer,
                    MatchingHardwareIds: hwIds,
                    Version: version,
                    ReleaseDate: releaseDate,
                    DownloadUrl: null,
                    ChecksumSha256: null,
                    SignatureStatus: SignatureStatus.Valid,
                    IsWhql: true));
            }

            return packages;
        }, cancellationToken);
    }

    private static string? ExtractVersionFromTitle(string title)
    {
        Match match = VersionRegex().Match(title);
        return match.Success ? match.Value : null;
    }

    [GeneratedRegex(@"\b\d+\.\d+\.\d+(?:\.\d+)?\b")]
    private static partial Regex VersionRegex();
}
