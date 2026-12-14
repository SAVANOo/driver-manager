using System.Diagnostics;
using System.Globalization;
using System.Text;
using DriverManager.Core.Catalog;
using DriverManager.Core.Models;
using DriverManager.Tests.Performance;

namespace DriverManager.Tests.Catalog;

/// <summary>
/// Regression budgets for Update Catalog parsing and driver ranking (PERF-10).
/// Runs on deterministic in-memory fixtures only (no file, network or database I/O).
/// </summary>
[Trait("Category", "Performance")]
public sealed class CatalogPerformanceBudgetTests
{
    internal const int ParserIterations = 100;
    internal const int RankingIterations = 100;

    internal static readonly TimeSpan ParserBudget = TimeSpan.FromMilliseconds(1500);
    internal static readonly TimeSpan RankingBudget = TimeSpan.FromMilliseconds(1500);

    [Fact]
    public void PerformanceBudget_RejectsElapsedAboveBudget()
    {
        Assert.True(PerformanceBudget.IsWithin(TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(1500)));
        Assert.True(PerformanceBudget.IsWithin(TimeSpan.FromMilliseconds(1499), TimeSpan.FromMilliseconds(1500)));
        Assert.False(PerformanceBudget.IsWithin(TimeSpan.FromMilliseconds(1501), TimeSpan.FromMilliseconds(1500)));
        Assert.False(PerformanceBudget.IsWithin(TimeSpan.FromMilliseconds(-1), TimeSpan.FromMilliseconds(1500)));
    }

    [Fact]
    public void UpdateCatalogHtmlParser_StaysWithinBudget()
    {
        string html = BuildSearchHtml(rowCount: 32);
        const string dialogHtml = """
            <script>
              downloadInformation[0].files[0].url = 'https://catalog.s.download.windowsupdate.com/d/msdownload/update/driver/2026/12/sample_12345.cab';
            </script>
            """;

        // Warm-up outside the measured window (JIT and generated regex initialization).
        for (int i = 0; i < 5; i++)
        {
            _ = UpdateCatalogHtmlParser.ParseSearchResults(html);
            _ = UpdateCatalogHtmlParser.ParseDownloadUrl(dialogHtml);
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        int totalRows = 0;
        for (int i = 0; i < ParserIterations; i++)
        {
            IReadOnlyList<CatalogSearchRow> rows = UpdateCatalogHtmlParser.ParseSearchResults(html);
            totalRows += rows.Count;
            Assert.NotNull(UpdateCatalogHtmlParser.ParseDownloadUrl(dialogHtml));
        }

        stopwatch.Stop();

        Assert.Equal(32 * ParserIterations, totalRows);
        Assert.True(
            PerformanceBudget.IsWithin(stopwatch.Elapsed, ParserBudget),
            PerformanceBudget.ExceededMessage(
                $"UpdateCatalogHtmlParser ({ParserIterations} iterações, 32 linhas)",
                stopwatch.Elapsed,
                ParserBudget));
    }

    [Fact]
    public void VersionRankingEngine_StaysWithinBudget()
    {
        (List<DeviceInventoryItem> inventory, List<DriverPackage> packages) = BuildRankingFixture(deviceCount: 24);
        var engine = new VersionRankingEngine();
        IReadOnlySet<string> ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"PCI\VEN_0000&DEV_0000" };

        // Warm-up outside the measured window.
        for (int i = 0; i < 5; i++)
        {
            _ = engine.Evaluate(inventory, packages, ignored, RankingPolicy.StabilityFirst);
            _ = engine.Evaluate(inventory, packages, ignored, RankingPolicy.LatestFirst);
        }

        Stopwatch stopwatch = Stopwatch.StartNew();
        int totalCandidates = 0;
        for (int i = 0; i < RankingIterations; i++)
        {
            RankingPolicy policy = i % 2 == 0 ? RankingPolicy.StabilityFirst : RankingPolicy.LatestFirst;
            IReadOnlyList<DriverCandidate> candidates = engine.Evaluate(inventory, packages, ignored, policy);
            totalCandidates += candidates.Count;
        }

        stopwatch.Stop();

        Assert.True(totalCandidates > 0, "Fixture de ranking não produziu candidatos.");
        Assert.True(
            PerformanceBudget.IsWithin(stopwatch.Elapsed, RankingBudget),
            PerformanceBudget.ExceededMessage(
                $"VersionRankingEngine ({RankingIterations} iterações, {inventory.Count} dispositivos x {packages.Count} pacotes)",
                stopwatch.Elapsed,
                RankingBudget));
    }

    internal static string BuildSearchHtml(int rowCount)
    {
        var html = new StringBuilder(rowCount * 1024);
        html.AppendLine("<table>");
        for (int i = 0; i < rowCount; i++)
        {
            string id = $"{i:x8}-0000-0000-0000-000000000000";
            int month = (i % 12) + 1;
            string version = $"32.0.{i % 10}.{1000 + i}";
            string row = string.Create(
                CultureInfo.InvariantCulture,
                $"""
                <tr id="{id}_R0" class="results">
                  <td><input type="checkbox" /></td>
                  <td><a href="#">Fabricante {i % 8} - Display - {version}</a></td>
                  <td>Windows 11</td>
                  <td>Drivers (Display)</td>
                  <td>{month:00}/15/2026</td>
                  <td>{version}</td>
                  <td>450.2 MB</td>
                </tr>
                """);
            html.AppendLine(row);
        }

        html.AppendLine("</table>");
        return html.ToString();
    }

    internal static (List<DeviceInventoryItem> Inventory, List<DriverPackage> Packages) BuildRankingFixture(int deviceCount)
    {
        var inventory = new List<DeviceInventoryItem>(deviceCount);
        var packages = new List<DriverPackage>(deviceCount * 2 + 4);

        for (int i = 0; i < deviceCount; i++)
        {
            string hwId = $@"PCI\VEN_{i:x4}&DEV_{i + 100:x4}";
            DeviceStatus status = i % 4 == 0 ? DeviceStatus.MissingDriver : DeviceStatus.Ok;
            InstalledDriver? installed = status == DeviceStatus.MissingDriver
                ? null
                : new InstalledDriver(
                    DriverVersion: $"32.0.{i % 10}.{900 + i}",
                    DriverDate: new DateOnly(2025, 1, 1).AddDays(i),
                    ProviderName: $"Fabricante {i % 8}",
                    InfName: $"oem{i}.inf",
                    IsSigned: true);

            inventory.Add(new DeviceInventoryItem(
                new Device(
                    DeviceId: $@"PCI\VEN_{i:x4}&DEV_{i + 100:x4}\{i}",
                    Name: $"Dispositivo {i}",
                    Manufacturer: $"Fabricante {i % 8}",
                    DeviceClass: "Display",
                    HardwareIds: [hwId],
                    CompatibleIds: [],
                    Status: status,
                    ConfigManagerErrorCode: status == DeviceStatus.MissingDriver ? 28u : 0u),
                installed));

            packages.Add(new DriverPackage(
                PackageId: $"wua:device-{i}",
                Source: ProviderSource.WindowsUpdate,
                Title: $"Driver WUA {i}",
                Manufacturer: $"Fabricante {i % 8}",
                MatchingHardwareIds: [hwId],
                Version: $"32.0.{i % 10}.{1000 + i}",
                ReleaseDate: new DateOnly(2025, 6, 1).AddDays(i),
                DownloadUrl: null,
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: true));

            packages.Add(new DriverPackage(
                PackageId: $"cat:device-{i}",
                Source: ProviderSource.MicrosoftUpdateCatalog,
                Title: $"Driver Catalog {i}",
                Manufacturer: $"Fabricante {i % 8}",
                MatchingHardwareIds: [hwId],
                Version: $"32.0.{i % 10}.{1500 + i}",
                ReleaseDate: new DateOnly(2026, 10, 1).AddDays(i),
                DownloadUrl: $"https://example.com/device-{i}.cab",
                ChecksumSha256: null,
                SignatureStatus: i % 2 == 0 ? SignatureStatus.Valid : SignatureStatus.Unknown,
                IsWhql: i % 3 == 0));
        }

        for (int i = 0; i < 4; i++)
        {
            packages.Add(new DriverPackage(
                PackageId: $"winget:runtime-{i}",
                Source: ProviderSource.GameRuntime,
                Title: $"Runtime {i}",
                Manufacturer: "Microsoft",
                MatchingHardwareIds: [],
                Version: $"9.{i}.100",
                ReleaseDate: null,
                DownloadUrl: null,
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: false,
                InstallCommand: $"winget install Runtime.{i}"));
        }

        return (inventory, packages);
    }
}
