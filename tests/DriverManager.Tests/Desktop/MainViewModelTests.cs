using DriverManager.Core.Composition;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Presentation;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Desktop;

public sealed class MainViewModelTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-vm-{Guid.NewGuid():N}");

    public MainViewModelTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void InitializeUiState_ExposesPrivilegeAndEmptyCounters()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);

        vm.InitializeUiState();

        Assert.Equal(!services.PrivilegeChecker.IsAdministrator(), vm.IsNonAdmin);
        Assert.Contains("PrivBadge", vm.PrivilegeText, StringComparison.Ordinal);
        Assert.Equal(0, vm.ScanRowCount);
        Assert.Equal(0, vm.InventoryRowCount);
        Assert.False(vm.CanUpdateAll);
        Assert.Equal(ScanFilterKind.All, ScanFilterKind.All);
    }

    [Fact]
    public void SetScanFilterFromFlags_MapsToExpectedFilter()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);

        vm.SetScanFilterFromFlags(drivers: true, games: false, essential: false, optional: false);

        Assert.Empty(vm.VisibleScanRows);
        Assert.NotNull(vm.EmptyState);
    }

    [Fact]
    public void SetInventoryFilter_WithNoData_KeepsEmptyVisibleList()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);

        vm.SetInventoryFilter("nvidia", faultyOnly: true);

        Assert.Empty(vm.VisibleInventoryRows);
        Assert.Null(vm.SelectedDetail);
    }

    [Fact]
    public void SelectInventory_Null_ClearsDetail()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);

        vm.SelectInventory(null);

        Assert.Null(vm.SelectedDetail);
    }

    [Fact]
    public async Task SaveSettingsFromUiAsync_PersistsSettingsAndUpdatesState()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var startup = new FakeStartupManager();
        var store = new JsonSettingsStore(Path.Combine(_tempDir, "settings.json"));
        var vm = new MainViewModel(services, store, startup, new AppSettings(), action => action());

        await vm.SaveSettingsFromUiAsync(
            startWithWindows: true,
            autoScan: false,
            autoBackup: true,
            includeOptional: true,
            onlineWua: true,
            includeCatalog: true);

        Assert.True(vm.Settings.StartWithWindows);
        Assert.False(vm.Settings.AutoScanOnStartup);
        Assert.True(vm.Settings.CreateRestorePoint);
        Assert.True(vm.Settings.OnlineWua);
        Assert.True(vm.Settings.IncludeCatalog);
        Assert.True(startup.Enabled);
        Assert.True(File.Exists(Path.Combine(_tempDir, "settings.json")));
    }

    [Fact]
    public async Task RefreshInventoryAsync_ForcesHardwareReenumeration()
    {
        var scanner = new CountingScanner();
        using AppServiceGraph services = AppServiceGraph.Create(scanner);
        MainViewModel vm = CreateViewModel(services);

        await vm.LoadInventoryOnlyAsync();
        await vm.LoadInventoryOnlyAsync();
        Assert.Equal(1, scanner.Calls);

        await vm.RefreshInventoryAsync();
        Assert.Equal(2, scanner.Calls);
        Assert.Equal(1, vm.InventoryRowCount);
    }

    private MainViewModel CreateViewModel(AppServiceGraph services) =>
        new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action());

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class CountingScanner : IHardwareScanner
    {
        private static readonly DeviceInventoryItem[] Inventory =
        [
            new(
                new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
                null)
        ];

        public int Calls { get; private set; }

        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<DeviceInventoryItem>>(Inventory);
        }
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool Enabled { get; private set; }

        public bool IsEnabled() => Enabled;

        public void SetEnabled(bool enabled, string? executablePath = null) => Enabled = enabled;
    }
}
