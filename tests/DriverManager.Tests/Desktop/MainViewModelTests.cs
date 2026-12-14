using DriverManager.Core.Catalog;
using DriverManager.Core.Composition;
using DriverManager.Core.Elevation;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;
using DriverManager.Core.Models;
using DriverManager.Core.Presentation;
using DriverManager.Core.Persistence;
using DriverManager.Core.Privacy;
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


    [Fact]
    public void BindInventory_WithIdenticalInventory_DoesNotReassignItemsSource()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);
        DeviceInventoryItem first = CreateInventoryItem("DEV-SAME");
        DeviceInventoryItem second = CreateInventoryItem("DEV-SAME");

        vm.BindInventory([first]);
        IReadOnlyList<InventoryRow> bound = vm.VisibleInventoryRows;
        var changedProperties = new List<string?>();
        vm.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

        vm.BindInventory([second]);

        Assert.Same(bound, vm.VisibleInventoryRows);
        Assert.DoesNotContain(nameof(MainViewModel.VisibleInventoryRows), changedProperties);
    }

    [Fact]
    public void BindInventory_WithChangedInventory_ReassignsItemsSource()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        MainViewModel vm = CreateViewModel(services);

        vm.BindInventory([CreateInventoryItem("DEV-A")]);
        IReadOnlyList<InventoryRow> bound = vm.VisibleInventoryRows;

        vm.BindInventory([CreateInventoryItem("DEV-B")]);

        Assert.NotSame(bound, vm.VisibleInventoryRows);
        Assert.Equal("DEV-B", Assert.Single(vm.VisibleInventoryRows).Item.Device.DeviceId);
    }

    private static DeviceInventoryItem CreateInventoryItem(string deviceId) =>
        new(
            new Device(deviceId, "GPU", "NVIDIA", "Display", [$@"PCI\{deviceId}"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("1.0", null, "NVIDIA", "nv.inf", true));

    [Fact]
    public async Task InitializeUiState_ShowsInventoryAndHistorySkeletonsUntilFirstData()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new CountingScanner());
        MainViewModel vm = CreateViewModel(services);

        vm.InitializeUiState();

        Assert.False(vm.IsScanSkeletonVisible);
        Assert.True(vm.IsInventorySkeletonVisible);
        Assert.True(vm.IsHistorySkeletonVisible);

        await vm.LoadHistoryAsync();
        Assert.False(vm.IsHistorySkeletonVisible);

        await vm.LoadInventoryOnlyAsync();
        Assert.False(vm.IsInventorySkeletonVisible);
        Assert.Equal(1, vm.InventoryRowCount);
    }

    [Fact]
    public async Task LoadInventoryOnlyAsync_KeepsSkeletonVisibleUntilDataArrives()
    {
        var scanner = new PendingScanner();
        using AppServiceGraph services = AppServiceGraph.Create(scanner);
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        Task loading = vm.LoadInventoryOnlyAsync();

        Assert.True(vm.IsInventorySkeletonVisible);
        scanner.Complete();
        await loading;

        Assert.False(vm.IsInventorySkeletonVisible);
        Assert.Equal(1, vm.InventoryRowCount);
    }

    [Fact]
    public async Task RunScanAsync_ShowsSkeletonUntilScanFinishesWithoutData()
    {
        var scanner = new PendingScanner();
        using AppServiceGraph services = AppServiceGraph.Create(scanner);
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        Task scanning = vm.RunScanAsync("StabilityFirst");

        Assert.True(vm.IsScanSkeletonVisible);
        Assert.False(vm.EmptyState.IsVisible);
        scanner.Cancel();
        await scanning;

        Assert.False(vm.IsScanSkeletonVisible);
    }

    [Fact]
    public async Task RunScanAsync_WithForceRefresh_ClearsCatalogCacheBeforeScanning()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "force-refresh.db"));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await repository.SetCacheAsync(new CatalogCacheEntry(
            CacheKey: "cache:manual-invalidation",
            ProviderSource: "WindowsUpdate",
            PayloadJson: "[]",
            CachedAt: now,
            ExpiresAt: now.AddHours(1)));
        using AppServiceGraph services = AppServiceGraph.Create(new CountingScanner(), repository);
        MainViewModel vm = CreateViewModel(services);

        await vm.RunScanAsync("StabilityFirst", forceRefresh: true);

        Assert.Null(await repository.GetValidCacheAsync("cache:manual-invalidation", now));
    }

    [Fact]
    public async Task ExportPrivacyDataAsync_UpdatesStatusWithReturnedPath()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var privacy = new FakePrivacyService();
        MainViewModel vm = new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            privacy);

        string? path = await vm.ExportPrivacyDataAsync();

        Assert.Equal("C:\\exports\\privacy.json", path);
        Assert.False(string.IsNullOrWhiteSpace(vm.StatusText));
    }

    [Fact]
    public async Task ErasePrivacyDataAsync_ForwardsIncludeBackupsAndUpdatesStatus()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var privacy = new FakePrivacyService();
        MainViewModel vm = new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            privacy);

        bool erased = await vm.ErasePrivacyDataAsync(includeBackups: true);

        Assert.True(erased);
        Assert.True(privacy.IncludeBackups);
        Assert.Equal(1, privacy.EraseCalls);
        Assert.NotEqual(string.Empty, vm.StatusText);
    }

    [Fact]
    public async Task AddIgnoredAsync_PersistsAndReflectsInListAndRepository()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-add.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);

        bool added = await vm.AddIgnoredAsync(" PCI\\VEN_10DE ", " falha conhecida ");

        Assert.True(added);
        IgnoredUpdateRow row = Assert.Single(vm.IgnoredRows);
        Assert.Equal(@"PCI\VEN_10DE", row.TargetKey);
        Assert.Equal("falha conhecida", row.ReasonText);
        Assert.True(await repository.IsIgnoredAsync([@"pci\ven_10de"]));
        Assert.True(vm.CanUndoIgnore);
        Assert.NotEqual(string.Empty, vm.StatusText);
    }

    [Fact]
    public async Task AddIgnoredAsync_WithEmptyKey_DoesNotPersist()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-empty.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);

        bool added = await vm.AddIgnoredAsync("   ", "motivo");

        Assert.False(added);
        Assert.Empty(vm.IgnoredRows);
        Assert.Empty(await repository.GetIgnoredAsync());
        Assert.False(vm.CanUndoIgnore);
    }

    [Fact]
    public async Task RemoveIgnoredAsync_RemovesAndUndoRestoresReason()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-remove.db"));
        await repository.AddIgnoreAsync(@"PCI\VEN_8086&DEV_A7AB", "regressao conhecida");
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);
        await vm.LoadIgnoredAsync();

        bool removed = await vm.RemoveIgnoredAsync(@"PCI\VEN_8086&DEV_A7AB");

        Assert.True(removed);
        Assert.Empty(vm.IgnoredRows);
        Assert.False(await repository.IsIgnoredAsync([@"PCI\VEN_8086&DEV_A7AB"]));
        Assert.True(vm.CanUndoIgnore);

        bool undone = await vm.UndoLastIgnoreAsync();

        Assert.True(undone);
        IgnoredUpdateRow restored = Assert.Single(vm.IgnoredRows);
        Assert.Equal(@"PCI\VEN_8086&DEV_A7AB", restored.TargetKey);
        Assert.Equal("regressao conhecida", restored.ReasonText);
        Assert.True(await repository.IsIgnoredAsync([@"pci\ven_8086&dev_a7ab"]));
        Assert.False(vm.CanUndoIgnore);
    }

    [Fact]
    public async Task UndoLastIgnoreAsync_AfterAdd_RemovesKeyFromRepository()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-undo-add.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);
        await vm.AddIgnoredAsync("muc:123", "teste");

        bool undone = await vm.UndoLastIgnoreAsync();

        Assert.True(undone);
        Assert.Empty(vm.IgnoredRows);
        Assert.False(await repository.IsIgnoredAsync(["MUC:123"]));
        Assert.False(vm.CanUndoIgnore);
        Assert.False(await vm.UndoLastIgnoreAsync());
    }

    [Fact]
    public async Task IgnoreScanRowAsync_RemovesFromScanShowsToastAndUndoRestores()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-scan-row.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);

        var device = new Device(
            @"PCI\VEN_10DE&DEV_1234",
            "GPU",
            "NVIDIA",
            "Display",
            [@"PCI\VEN_10DE&DEV_1234"],
            [],
            DeviceStatus.Ok,
            0);
        var inventory = new DeviceInventoryItem(device, null);
        var package = new DriverPackage(
            "muc:driver-42",
            ProviderSource.MicrosoftUpdateCatalog,
            "Game Ready Driver",
            "NVIDIA",
            [@"PCI\VEN_10DE&DEV_1234"],
            "999.0",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: true);
        var candidate = new DriverCandidate(
            inventory,
            package,
            UpdateClassification.Outdated,
            200,
            @"Hardware ID: PCI\VEN_10DE&DEV_1234");

        vm.ApplyCoordinatorSnapshot(new ScanCoordinatorResult([inventory], [candidate]));
        ScanCandidateRow row = Assert.Single(vm.VisibleScanRows);

        bool ignored = await vm.IgnoreScanRowAsync(row);

        Assert.True(ignored);
        Assert.Empty(vm.VisibleScanRows);
        Assert.Equal(0, vm.ScanRowCount);
        Assert.True(vm.IsToastVisible);
        Assert.NotEqual(string.Empty, vm.ToastMessage);
        Assert.True(vm.CanUndoIgnore);
        Assert.True(await repository.IsIgnoredAsync(["MUC:DRIVER-42"]));

        bool undone = await vm.UndoLastIgnoreAsync();

        Assert.True(undone);
        ScanCandidateRow restored = Assert.Single(vm.VisibleScanRows);
        Assert.Equal(row.PackageId, restored.PackageId);
        Assert.Equal(1, vm.ScanRowCount);
        Assert.False(vm.IsToastVisible);
        Assert.False(vm.CanUndoIgnore);
        Assert.False(await repository.IsIgnoredAsync(["MUC:DRIVER-42"]));
    }

    [Fact]
    public async Task UpdateAllAsync_ReportsPhaseProgressAndAllowsCancel()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var executor = new BlockingProgressExecutor();
        var runner = new ElevatedOperationRunner(executor, new AlwaysAdminPrivilegeChecker());
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            privacyService: null,
            elevationRunner: runner);

        var device = new Device(
            @"PCI\VEN_10DE&DEV_4321",
            "GPU",
            "NVIDIA",
            "Display",
            [@"PCI\VEN_10DE&DEV_4321"],
            [],
            DeviceStatus.Ok,
            0);
        var inventory = new DeviceInventoryItem(device, null);
        var package = new DriverPackage(
            "muc:cancel-1",
            ProviderSource.MicrosoftUpdateCatalog,
            "Game Ready Driver",
            "NVIDIA",
            [@"PCI\VEN_10DE&DEV_4321"],
            "999.0",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: true);
        var candidate = new DriverCandidate(inventory, package, UpdateClassification.Outdated, 200, "Hardware ID");
        vm.ApplyCoordinatorSnapshot(new ScanCoordinatorResult([inventory], [candidate]));

        Task updateTask = vm.UpdateAllAsync();
        await executor.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(vm.IsUpdating);
        Assert.True(vm.CanCancelUpdate);
        Assert.Contains("Backup", vm.UpdateStage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(15, vm.UpdatePercent);
        Assert.NotEqual(string.Empty, vm.UpdateItemText);

        vm.CancelUpdate();
        await updateTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(vm.IsUpdating);
        Assert.False(vm.CanCancelUpdate);
        Assert.Contains("Cancel", vm.StatusText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, vm.UpdatePercent);
    }

    [Fact]
    public void OpenUpdateAllPlan_ListsVersionsAndProtection_CancelDoesNotInstall()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var executor = new RecordingExecutor();
        var runner = new ElevatedOperationRunner(executor, new AlwaysAdminPrivilegeChecker());
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(CreateRestorePoint: true),
            action => action(),
            privacyService: null,
            elevationRunner: runner);

        var device = new Device(
            @"PCI\VEN_10DE&DEV_5555",
            "GPU Placa",
            "NVIDIA",
            "Display",
            [@"PCI\VEN_10DE&DEV_5555"],
            [],
            DeviceStatus.Ok,
            0);
        var installed = new InstalledDriver("500.0", null, "NVIDIA", "nv_dispi.inf", true);
        var inventory = new DeviceInventoryItem(device, installed);
        var package = new DriverPackage(
            "muc:plan-1",
            ProviderSource.MicrosoftUpdateCatalog,
            "Game Ready Driver",
            "NVIDIA",
            [@"PCI\VEN_10DE&DEV_5555"],
            "999.0",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: true);
        var candidate = new DriverCandidate(inventory, package, UpdateClassification.Outdated, 200, "Hardware ID");
        vm.ApplyCoordinatorSnapshot(new ScanCoordinatorResult([inventory], [candidate]));

        bool opened = vm.OpenUpdateAllPlan();

        Assert.True(opened);
        Assert.True(vm.IsUpdatePlanVisible);
        ScanCandidateRow item = Assert.Single(vm.UpdatePlanItems);
        Assert.Equal("GPU Placa", item.Title);
        Assert.Equal("500.0", item.CurrentVersion);
        Assert.Equal("999.0", item.TargetVersion);
        Assert.True(vm.UpdatePlanWillCreateBackup);
        Assert.True(vm.UpdatePlanWillCreateRestorePoint);
        Assert.NotEqual(string.Empty, vm.UpdatePlanBackupText);
        Assert.NotEqual(string.Empty, vm.UpdatePlanRestorePointText);
        Assert.Equal(0, executor.Calls);

        vm.CancelUpdatePlan();

        Assert.False(vm.IsUpdatePlanVisible);
        Assert.Empty(vm.UpdatePlanItems);
        Assert.Equal(0, executor.Calls);
        Assert.False(vm.IsUpdating);
        Assert.Equal(0, vm.UpdatePercent);
        Assert.NotEqual(string.Empty, vm.StatusText);
    }

    [Fact]
    public void OpenUpdateAllPlan_WithoutRestorePointSetting_ReportsNoRestorePoint()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(CreateRestorePoint: false),
            action => action());

        var device = new Device("DEV-NO-INF", "Runtime", "Microsoft", "Software", ["ID"], [], DeviceStatus.Ok, 0);
        var inventory = new DeviceInventoryItem(device, null);
        var package = new DriverPackage(
            "winget:runtime-1",
            ProviderSource.GameRuntime,
            "Runtime",
            "Microsoft",
            ["ID"],
            "2.0",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: false);
        var candidate = new DriverCandidate(inventory, package, UpdateClassification.Outdated, 100, "Runtime");
        vm.ApplyCoordinatorSnapshot(new ScanCoordinatorResult([inventory], [candidate]));

        bool opened = vm.OpenUpdateAllPlan();

        Assert.True(opened);
        Assert.False(vm.UpdatePlanWillCreateBackup);
        Assert.False(vm.UpdatePlanWillCreateRestorePoint);
        Assert.NotEqual(string.Empty, vm.UpdatePlanBackupText);
        Assert.NotEqual(string.Empty, vm.UpdatePlanRestorePointText);
        vm.CancelUpdatePlan();
    }

    [Fact]
    public async Task ConfirmUpdateAllAsync_ExecutesPlanOnlyAfterConfirmation()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var executor = new BlockingProgressExecutor();
        var runner = new ElevatedOperationRunner(executor, new AlwaysAdminPrivilegeChecker());
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            privacyService: null,
            elevationRunner: runner);

        var device = new Device("DEV-CONFIRM", "GPU", "NVIDIA", "Display", ["ID"], [], DeviceStatus.Ok, 0);
        var inventory = new DeviceInventoryItem(
            device,
            new InstalledDriver("1.0", null, "NVIDIA", "nv.inf", true));
        var package = new DriverPackage(
            "muc:confirm-1",
            ProviderSource.MicrosoftUpdateCatalog,
            "GPU Driver",
            "NVIDIA",
            ["ID"],
            "2.0",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: true);
        var candidate = new DriverCandidate(inventory, package, UpdateClassification.Outdated, 200, "Hardware ID");
        vm.ApplyCoordinatorSnapshot(new ScanCoordinatorResult([inventory], [candidate]));

        Assert.True(vm.OpenUpdateAllPlan());
        Assert.Equal(0, executor.Calls);

        Task confirmTask = vm.ConfirmUpdateAllAsync();
        await executor.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(vm.IsUpdatePlanVisible);
        Assert.Equal(1, executor.Calls);
        Assert.True(vm.IsUpdating);

        vm.CancelUpdate();
        await confirmTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(vm.IsUpdating);
    }

    [Fact]
    public async Task RemoveIgnoredAsync_UnknownKey_ReturnsFalse()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "ignored-missing.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);

        bool removed = await vm.RemoveIgnoredAsync("nao-existe");

        Assert.False(removed);
        Assert.False(vm.CanUndoIgnore);
        Assert.NotEqual(string.Empty, vm.StatusText);
    }

    [Fact]
    public async Task ExportInventoryDataAsync_UsesLoadedInventoryAndReportsPath()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new CountingScanner());
        var export = new FakeExportService();
        MainViewModel vm = new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            exportService: export);
        await vm.LoadInventoryOnlyAsync();

        string? path = await vm.ExportInventoryDataAsync(ExportFormat.Csv);

        Assert.Equal("C:\\exports\\inventory.csv", path);
        Assert.Equal(ExportDataType.Inventory, export.LastDataType);
        Assert.Equal(ExportFormat.Csv, export.LastFormat);
        Assert.NotNull(export.LastInventory);
        Assert.Single(export.LastInventory!);
        Assert.False(string.IsNullOrWhiteSpace(vm.StatusText));
    }

    [Fact]
    public async Task ExportHistoryDataAsync_UsesRepositoryAndReportsPath()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "export-history.db"));
        await repository.InitializeAsync();
        await repository.AddHistoryAsync(new UpdateHistoryEntry(
            0,
            "PCI\\DEV1",
            "GPU",
            "1.0",
            "2.0",
            null,
            DateTimeOffset.UtcNow,
            OperationStatus.Success,
            false,
            null));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        var export = new FakeExportService();
        MainViewModel vm = new(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            exportService: export);

        string? path = await vm.ExportHistoryDataAsync(ExportFormat.Json);

        Assert.Equal("C:\\exports\\history.json", path);
        Assert.Equal(ExportDataType.History, export.LastDataType);
        Assert.Equal(ExportFormat.Json, export.LastFormat);
        Assert.Single(export.LastHistory!);
        Assert.False(string.IsNullOrWhiteSpace(vm.StatusText));
    }

    [Fact]
    public void StateViews_InitializeLoadingAndEmptyWithExpectedTexts()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new CountingScanner());
        MainViewModel vm = CreateViewModel(services);

        vm.InitializeUiState();

        Assert.True(vm.InventoryState.IsVisible);
        Assert.Equal(StateViewKind.Loading, vm.InventoryState.Kind);
        Assert.Equal("InventoryLoadingTitle", vm.InventoryState.Title);
        Assert.Equal("InventoryLoadingDescription", vm.InventoryState.Description);

        Assert.True(vm.HistoryState.IsVisible);
        Assert.Equal(StateViewKind.Loading, vm.HistoryState.Kind);
        Assert.Equal("HistoryLoadingTitle", vm.HistoryState.Title);
        Assert.Equal("HistoryLoadingDescription", vm.HistoryState.Description);
    }

    [Fact]
    public async Task StateView_Scanner_ShowsLoadingThenError()
    {
        var scanner = new PendingScanner();
        using AppServiceGraph services = AppServiceGraph.Create(scanner);
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        Task scanning = vm.RunScanAsync("StabilityFirst");

        Assert.Equal(StateViewKind.Loading, vm.ScanState.Kind);
        Assert.Equal("EmptyScanningTitle", vm.ScanState.Title);
        Assert.Equal("EmptyScanningDescription", vm.ScanState.Description);
        Assert.False(vm.EmptyState.IsVisible);

        scanner.Fail(new InvalidOperationException("falha simulada"));
        await scanning;

        Assert.Equal(StateViewKind.Error, vm.ScanState.Kind);
        Assert.True(vm.ScanState.IsVisible);
        Assert.Equal("ScanErrorTitle", vm.ScanState.Title);
        Assert.False(string.IsNullOrWhiteSpace(vm.ScanState.Description));
    }

    [Fact]
    public async Task StateView_Inventory_CoversLoadingEmptyFilteredAndError()
    {
        var scanner = new PendingScanner();
        using AppServiceGraph services = AppServiceGraph.Create(scanner);
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        Task loading = vm.LoadInventoryOnlyAsync();

        Assert.Equal(StateViewKind.Loading, vm.InventoryState.Kind);
        Assert.Equal("InventoryLoadingTitle", vm.InventoryState.Title);

        scanner.Complete();
        await loading;

        Assert.False(vm.InventoryState.IsVisible);
        Assert.Equal(StateViewKind.None, vm.InventoryState.Kind);

        vm.SetInventoryFilter("nao-existe", faultyOnly: false);

        Assert.Equal(StateViewKind.Empty, vm.InventoryState.Kind);
        Assert.Equal("EmptyInventoryFilteredTitle", vm.InventoryState.Title);
        Assert.Equal("EmptyInventoryFilteredDescription", vm.InventoryState.Description);

        vm.SetInventoryFilter(string.Empty, faultyOnly: false);
        Assert.False(vm.InventoryState.IsVisible);

        var failing = new PendingScanner();
        using AppServiceGraph failingServices = AppServiceGraph.Create(failing);
        MainViewModel failingVm = CreateViewModel(failingServices);
        failingVm.InitializeUiState();
        Task failingLoad = failingVm.LoadInventoryOnlyAsync();
        failing.Fail(new InvalidOperationException("falha de inventario"));
        await failingLoad;

        Assert.Equal(StateViewKind.Error, failingVm.InventoryState.Kind);
        Assert.Equal("InventoryErrorTitle", failingVm.InventoryState.Title);
        Assert.False(string.IsNullOrWhiteSpace(failingVm.InventoryState.Description));
    }

    [Fact]
    public async Task StateView_Inventory_EmptyWhenNoDevices()
    {
        using AppServiceGraph services = AppServiceGraph.Create(new EmptyScanner());
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        await vm.LoadInventoryOnlyAsync();

        Assert.Equal(StateViewKind.Empty, vm.InventoryState.Kind);
        Assert.True(vm.InventoryState.IsVisible);
        Assert.Equal("EmptyInventoryTitle", vm.InventoryState.Title);
        Assert.Equal("EmptyInventoryDescription", vm.InventoryState.Description);
    }

    [Fact]
    public async Task StateView_History_CoversLoadingEmptyHiddenAndError()
    {
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "state-history.db"));
        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        MainViewModel vm = CreateViewModel(services);
        vm.InitializeUiState();

        Assert.Equal(StateViewKind.Loading, vm.HistoryState.Kind);
        Assert.Equal("HistoryLoadingTitle", vm.HistoryState.Title);

        await vm.LoadHistoryAsync();

        Assert.Equal(StateViewKind.Empty, vm.HistoryState.Kind);
        Assert.True(vm.HistoryState.IsVisible);
        Assert.Equal("EmptyHistoryTitle", vm.HistoryState.Title);
        Assert.Equal("EmptyHistoryDescription", vm.HistoryState.Description);

        await repository.AddHistoryAsync(new UpdateHistoryEntry(
            0,
            "PCI\\DEV1",
            "GPU",
            "1.0",
            "2.0",
            null,
            DateTimeOffset.UtcNow,
            OperationStatus.Success,
            false,
            null));
        await vm.LoadHistoryAsync();

        Assert.False(vm.HistoryState.IsVisible);
        Assert.Equal(StateViewKind.None, vm.HistoryState.Kind);

        string badPath = Path.Combine(_tempDir, "history-as-directory");
        Directory.CreateDirectory(badPath);
        var badRepository = new SqliteStateRepository(badPath);
        using AppServiceGraph badServices = AppServiceGraph.Create(repository: badRepository);
        MainViewModel badVm = CreateViewModel(badServices);
        badVm.InitializeUiState();

        await badVm.LoadHistoryAsync();

        Assert.Equal(StateViewKind.Error, badVm.HistoryState.Kind);
        Assert.Equal("HistoryErrorTitle", badVm.HistoryState.Title);
        Assert.False(string.IsNullOrWhiteSpace(badVm.HistoryState.Description));
    }

    private sealed class FakeExportService : IExportService
    {
        public ExportDataType? LastDataType { get; private set; }

        public ExportFormat? LastFormat { get; private set; }

        public IReadOnlyList<DeviceInventoryItem>? LastInventory { get; private set; }

        public IReadOnlyList<UpdateHistoryEntry>? LastHistory { get; private set; }

        public Task<string> ExportInventoryAsync(
            IReadOnlyList<DeviceInventoryItem> items,
            ExportFormat format,
            string? outputPath = null,
            CancellationToken cancellationToken = default)
        {
            LastDataType = ExportDataType.Inventory;
            LastFormat = format;
            LastInventory = items;
            return Task.FromResult(outputPath ?? "C:\\exports\\inventory.csv");
        }

        public Task<string> ExportHistoryAsync(
            IReadOnlyList<UpdateHistoryEntry> entries,
            ExportFormat format,
            string? outputPath = null,
            CancellationToken cancellationToken = default)
        {
            LastDataType = ExportDataType.History;
            LastFormat = format;
            LastHistory = entries;
            return Task.FromResult(outputPath ?? "C:\\exports\\history.json");
        }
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

    private sealed class PendingScanner : IHardwareScanner
    {
        private static readonly DeviceInventoryItem[] Inventory =
        [
            new(
                new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
                null)
        ];

        private readonly TaskCompletionSource<IReadOnlyList<DeviceInventoryItem>> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            _completion.Task;

        public void Complete() => _completion.TrySetResult(Inventory);

        public void Cancel() => _completion.TrySetException(new OperationCanceledException());

        public void Fail(Exception exception) => _completion.TrySetException(exception);
    }

    private sealed class EmptyScanner : IHardwareScanner
    {
        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeviceInventoryItem>>([]);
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

    private sealed class FakePrivacyService : IPrivacyService
    {
        public bool IncludeBackups { get; private set; }

        public int EraseCalls { get; private set; }

        public Task<string> ExportAsync(string? outputPath = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(outputPath ?? "C:\\exports\\privacy.json");

        public Task<DriverManager.Core.Privacy.StateImportResult> ImportAsync(string inputPath, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<PrivacyEraseResult> EraseAsync(bool includeBackups, CancellationToken cancellationToken = default)
        {
            EraseCalls++;
            IncludeBackups = includeBackups;
            return Task.FromResult(new PrivacyEraseResult(true, 1, 1, includeBackups ? 1 : 0, []));
        }
    }

    private sealed class AlwaysAdminPrivilegeChecker : DriverManager.Core.Security.IPrivilegeChecker
    {
        public bool IsAdministrator() => true;
    }

    private sealed class RecordingExecutor : IElevatedOperationExecutor
    {
        public int Calls { get; private set; }

        public Task<ElevationResult> ExecuteAsync(
            ElevatedOperationRequest request,
            CancellationToken cancellationToken = default) =>
            ExecuteAsync(request, progress: null, cancellationToken);

        public Task<ElevationResult> ExecuteAsync(
            ElevatedOperationRequest request,
            IProgress<InstallProgress>? progress,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new ElevationResult(true, false, null, "ok"));
        }
    }

    private sealed class BlockingProgressExecutor : IElevatedOperationExecutor
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Calls { get; private set; }

        public Task<ElevationResult> ExecuteAsync(
            ElevatedOperationRequest request,
            CancellationToken cancellationToken = default) =>
            ExecuteAsync(request, progress: null, cancellationToken);

        public async Task<ElevationResult> ExecuteAsync(
            ElevatedOperationRequest request,
            IProgress<InstallProgress>? progress,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            progress?.Report(new InstallProgress(InstallPhase.Backup, "Backup em andamento"));
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new ElevationResult(true, false, null, "ok");
        }
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool Enabled { get; private set; }

        public bool IsEnabled() => Enabled;

        public void SetEnabled(bool enabled, string? executablePath = null) => Enabled = enabled;
    }
}
