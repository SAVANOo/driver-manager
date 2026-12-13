using DriverManager.Core.Models;
using DriverManager.Core.Presentation;

namespace DriverManager.Tests.Desktop;

public sealed class ScanFilterStateTests
{
    private static readonly IReadOnlyList<ScanCandidateRow> Rows =
    [
        CreateRow("muc:1", isOptional: false, isGame: false),
        CreateRow("muc:2", isOptional: true, isGame: false),
        CreateRow("winget:3", isOptional: false, isGame: true),
        CreateRow("winget:4", isOptional: true, isGame: true)
    ];

    [Theory]
    [InlineData(ScanFilterKind.All, 4)]
    [InlineData(ScanFilterKind.Drivers, 2)]
    [InlineData(ScanFilterKind.Games, 2)]
    [InlineData(ScanFilterKind.Essential, 2)]
    [InlineData(ScanFilterKind.Optional, 2)]
    public void VisibleScanRows_AppliesEachFilter(ScanFilterKind kind, int expected)
    {
        var state = new ScanFilterState(KeyStringProvider.Instance) { Filter = kind };

        Assert.Equal(expected, state.VisibleScanRows(Rows).Count);
    }

    [Fact]
    public void CountForUpdateAll_RespectsIncludeOptional()
    {
        Assert.Equal(2, ScanFilterState.CountForUpdateAll(Rows, includeOptional: false));
        Assert.Equal(4, ScanFilterState.CountForUpdateAll(Rows, includeOptional: true));
    }

    [Fact]
    public void BuildEmptyState_HiddenWhenThereAreVisibleRows()
    {
        ScanEmptyState state = new ScanFilterState(KeyStringProvider.Instance).BuildEmptyState(filteredCount: 3, totalRows: 5, isScanning: false);

        Assert.False(state.IsVisible);
    }

    [Fact]
    public void BuildEmptyState_WhileScanning_UsesScanningCopy()
    {
        ScanEmptyState state = new ScanFilterState(KeyStringProvider.Instance).BuildEmptyState(filteredCount: 0, totalRows: 0, isScanning: true);

        Assert.True(state.IsVisible);
        Assert.Equal(KeyStringProvider.Instance.Text("EmptyScanningTitle"), state.Title);
    }

    [Fact]
    public void BuildEmptyState_WithNoRows_ShowsUpToDateCopy()
    {
        ScanEmptyState state = new ScanFilterState(KeyStringProvider.Instance).BuildEmptyState(filteredCount: 0, totalRows: 0, isScanning: false);

        Assert.Equal(KeyStringProvider.Instance.Text("EmptyUpToDateTitle"), state.Title);
        Assert.Equal(KeyStringProvider.Instance.Text("EmptyUpToDateDescription"), state.Description);
    }

    [Fact]
    public void BuildEmptyState_WithRowsButEmptyFilter_ShowsFilteredCopy()
    {
        ScanEmptyState state = new ScanFilterState(KeyStringProvider.Instance).BuildEmptyState(filteredCount: 0, totalRows: 4, isScanning: false);

        Assert.Equal(KeyStringProvider.Instance.Text("EmptyFilteredTitle"), state.Title);
    }

    [Theory]
    [InlineData(3, 4, false, true, "TooltipWillInstall")]
    [InlineData(3, 4, false, false, "TooltipNeedsElevation")]
    [InlineData(0, 0, false, true, "TooltipNothingToInstall")]
    [InlineData(0, 2, false, true, "TooltipOnlyOptional")]
    [InlineData(2, 2, true, true, "TooltipScanInProgress")]
    public void BuildUpdateAllTooltip_CoversEachBranch(
        int updateAllCount,
        int totalRows,
        bool isScanning,
        bool isAdministrator,
        string expectedKey)
    {
        string tooltip = new ScanFilterState(KeyStringProvider.Instance).BuildUpdateAllTooltip(updateAllCount, totalRows, isScanning, isAdministrator);

        Assert.Equal(KeyStringProvider.Instance.FormatText(expectedKey, updateAllCount), tooltip);
    }

    [Fact]
    public void VisibleInventoryRows_FiltersBySearchAndHealth()
    {
        var state = new ScanFilterState(KeyStringProvider.Instance) { InventorySearch = "nvidia" };
        IReadOnlyList<InventoryRow> rows = CreateInventoryRows();

        IReadOnlyList<InventoryRow> bySearch = state.VisibleInventoryRows(rows);
        Assert.Single(bySearch);

        state.FaultyOnly = true;
        state.InventorySearch = string.Empty;
        IReadOnlyList<InventoryRow> faulty = state.VisibleInventoryRows(rows);
        Assert.Single(faulty);
        Assert.False(faulty[0].IsHealthy);
    }

    [Fact]
    public void VisibleInventoryRows_SearchesHardwareIds()
    {
        var state = new ScanFilterState(KeyStringProvider.Instance) { InventorySearch = "VEN_10DE" };

        IReadOnlyList<InventoryRow> rows = state.VisibleInventoryRows(CreateInventoryRows());

        Assert.Single(rows);
        Assert.Contains("NVIDIA", rows[0].Name, StringComparison.Ordinal);
    }

    private static ScanCandidateRow CreateRow(string packageId, bool isOptional, bool isGame)
    {
        var device = new Device(
            $@"PCI\VEN_{packageId}",
            "Dispositivo",
            "Fabricante",
            "Display",
            [$@"PCI\VEN_{packageId}"],
            [],
            DeviceStatus.Ok,
            0);
        var item = new DeviceInventoryItem(device, null);
        var package = new DriverPackage(
            packageId,
            isGame ? ProviderSource.GameRuntime : ProviderSource.MicrosoftUpdateCatalog,
            "Pacote",
            "Fabricante",
            [],
            "1.0",
            null,
            "https://catalog.update.microsoft.com/x.cab",
            null,
            SignatureStatus.Valid,
            true,
            InstallCommand: null,
            IsOptional: isOptional);

        return ScanCandidateRow.FromCandidate(
            new DriverCandidate(item, package, UpdateClassification.Outdated, 1, "teste"));
    }

    private static IReadOnlyList<InventoryRow> CreateInventoryRows()
    {
        var healthy = new DeviceInventoryItem(
            new Device(@"PCI\VEN_10DE&DEV_1", "NVIDIA RTX", "NVIDIA", "Display", [@"PCI\VEN_10DE&DEV_1"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("1.0", null, "NVIDIA", "oem.inf", true));
        var faulty = new DeviceInventoryItem(
            new Device(@"USB\VID_1234", "Intel Bluetooth", "Intel", "Bluetooth", [@"USB\VID_1234"], [], DeviceStatus.Faulty, 10),
            null);

        return [InventoryRow.FromItem(healthy), InventoryRow.FromItem(faulty)];
    }
}
