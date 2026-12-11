using DriverManager.Core.Catalog;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Catalog;

public sealed class VersionRankingEngineTests
{
    [Fact]
    public void Evaluate_FiltersIgnored_ClassifiesAndRespectsPolicies()
    {
        var gpuDevice = new DeviceInventoryItem(
            new Device(
                DeviceId: @"PCI\VEN_10DE&DEV_28E1\1",
                Name: "NVIDIA GeForce RTX 4050",
                Manufacturer: "NVIDIA",
                DeviceClass: "Display",
                HardwareIds: [@"PCI\VEN_10DE&DEV_28E1"],
                CompatibleIds: [],
                Status: DeviceStatus.Ok,
                ConfigManagerErrorCode: 0),
            new InstalledDriver("32.0.15.7200", new DateOnly(2025, 1, 1), "NVIDIA", "oem23.inf", true));

        var missingDevice = new DeviceInventoryItem(
            new Device(
                DeviceId: @"PCI\VEN_8086&DEV_9999\2",
                Name: "Controlador Desconhecido",
                Manufacturer: null,
                DeviceClass: null,
                HardwareIds: [@"PCI\VEN_8086&DEV_9999"],
                CompatibleIds: [],
                Status: DeviceStatus.MissingDriver,
                ConfigManagerErrorCode: 28),
            InstalledDriver: null);

        var packages = new List<DriverPackage>
        {
            new(
                PackageId: "wua:gpu-stable",
                Source: ProviderSource.WindowsUpdate,
                Title: "NVIDIA Display 32.0.16.1000",
                Manufacturer: "NVIDIA",
                MatchingHardwareIds: [@"PCI\VEN_10DE&DEV_28E1"],
                Version: "32.0.16.1000",
                ReleaseDate: new DateOnly(2025, 6, 1),
                DownloadUrl: null,
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: true),
            new(
                PackageId: "cat:gpu-newer-nonwhql",
                Source: ProviderSource.MicrosoftUpdateCatalog,
                Title: "NVIDIA Display 32.0.16.3000",
                Manufacturer: "NVIDIA",
                MatchingHardwareIds: [@"PCI\VEN_10DE&DEV_28E1"],
                Version: "32.0.16.3000",
                ReleaseDate: new DateOnly(2026, 10, 1),
                DownloadUrl: "https://example.com/gpu.cab",
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Unknown,
                IsWhql: false),
            new(
                PackageId: "cat:missing-fix",
                Source: ProviderSource.MicrosoftUpdateCatalog,
                Title: "Intel Chipset Driver",
                Manufacturer: "Intel",
                MatchingHardwareIds: [@"PCI\VEN_8086&DEV_9999"],
                Version: "1.0.0.1",
                ReleaseDate: new DateOnly(2025, 3, 1),
                DownloadUrl: "https://example.com/chip.cab",
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: true),
            new(
                PackageId: "winget:Microsoft.DirectX",
                Source: ProviderSource.GameRuntime,
                Title: "DirectX End-User Runtime",
                Manufacturer: "Microsoft",
                MatchingHardwareIds: [],
                Version: "9.29.1974",
                ReleaseDate: null,
                DownloadUrl: null,
                ChecksumSha256: null,
                SignatureStatus: SignatureStatus.Valid,
                IsWhql: false,
                InstallCommand: "winget install Microsoft.DirectX")
        };

        var engine = new VersionRankingEngine();
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<DriverCandidate> stability = engine.Evaluate(
            [gpuDevice, missingDevice],
            packages,
            ignored,
            RankingPolicy.StabilityFirst);

        Assert.Equal(4, stability.Count);
        Assert.Equal(UpdateClassification.Missing, stability[0].Classification);

        // Under StabilityFirst, WHQL WUA package outranks newer non-WHQL catalog package for the GPU
        List<DriverCandidate> gpuStability = stability
            .Where(c => c.InventoryItem?.Device.DeviceId == gpuDevice.Device.DeviceId)
            .ToList();
        Assert.Equal("wua:gpu-stable", gpuStability[0].Package.PackageId);

        // Under LatestFirst, newer release date outranks older WHQL package
        IReadOnlyList<DriverCandidate> latest = engine.Evaluate(
            [gpuDevice],
            packages,
            ignored,
            RankingPolicy.LatestFirst);
        Assert.Equal("cat:gpu-newer-nonwhql", latest[0].Package.PackageId);

        // Ignored key filters out matching device
        IReadOnlyList<DriverCandidate> withIgnore = engine.Evaluate(
            [gpuDevice, missingDevice],
            packages,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"PCI\VEN_8086&DEV_9999" },
            RankingPolicy.StabilityFirst);
        Assert.DoesNotContain(withIgnore, c => c.Classification == UpdateClassification.Missing);
    }
}
