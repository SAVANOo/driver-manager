using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DriverManager.Core.Catalog;
using DriverManager.Core.Composition;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Elevation;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Presentation;
using DriverManager.Core.Privacy;
using DriverManager.Core.Retention;
using DriverManager.Core.Security;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.Accessibility;
using DriverManager.Desktop.Elevation;
using DriverManager.Desktop.Themes;

namespace DriverManager.Desktop.ViewModels;

/// <summary>
/// ViewModel principal do app desktop: estado, comandos e regras de apresentação.
/// Não referencia controles WPF; a View apenas mapeia propriedades e eventos.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly AppServiceGraph _services;
    private readonly JsonSettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly IScheduledScanManager _scheduledScanManager;
    private readonly IPrivilegeChecker _privilegeChecker;
    private readonly ElevatedOperationRunner _elevation;
    private readonly IPrivacyService _privacyService;
    private readonly IExportService _exportService;
    private readonly Action<Action> _dispatch;
    private readonly ScanFilterState _filters = new(ResourceStringProvider.Instance);
    private readonly HistoryFilterState _historyFilters = new();

    private AppSettings _settings;
    private List<ScanCandidateRow> _allScanRows = [];
    private List<InventoryRow> _allInventoryRows = [];
    private IReadOnlyList<DeviceInventoryItem> _allInventoryItems = [];
    private string? _inventorySignature;
    private CancellationTokenSource? _scanCancellation;
    private CancellationTokenSource? _updateCancellation;
    private bool _isScanning;
    private bool _isUpdating;
    private string _updateStage = string.Empty;
    private string _updateItemText = string.Empty;
    private int _updatePercent;
    private InstallPhase? _lastAnnouncedPhase;
    private int _lastAnnouncedItem;
    private string _statusText = string.Empty;
    private string _timingsText = string.Empty;
    private IReadOnlyList<ProviderDiagnosticRow> _diagnosticsRows = ProviderDiagnosticRow.FromTimings(null);
    private string _diagnosticsSummary = string.Empty;
    private string _scanStage = string.Empty;
    private int _scanPercent;
    private string _scanDevicesText = string.Empty;
    private string _scanSubtitle = string.Empty;
    private string _inventorySubtitle = string.Empty;
    private int _scanRowCount;
    private int _inventoryRowCount;
    private IReadOnlyList<ScanCandidateRow> _visibleScanRows = [];
    private IReadOnlyList<InventoryRow> _visibleInventoryRows = [];
    private IReadOnlyList<HistoryRow> _allHistoryRows = [];
    private IReadOnlyList<HistoryRow> _historyRows = [];
    private HistoryDetail? _selectedHistory;
    private ScanEmptyState _emptyState = new(false, string.Empty, string.Empty);
    private StateViewState _scanState = StateViewState.Hidden;
    private StateViewState _inventoryState = StateViewState.Hidden;
    private StateViewState _historyState = StateViewState.Hidden;
    private string _scanError = string.Empty;
    private string _inventoryError = string.Empty;
    private string _historyError = string.Empty;
    private string _updateAllLabel = string.Empty;
    private string _updateAllTooltip = string.Empty;
    private bool _canUpdateAll;
    private bool _isUpdatePlanVisible;
    private IReadOnlyList<ScanCandidateRow> _updatePlanItems = [];
    private string _updatePlanSummary = string.Empty;
    private string _updatePlanBackupText = string.Empty;
    private string _updatePlanRestorePointText = string.Empty;
    private bool _updatePlanWillCreateBackup;
    private bool _updatePlanWillCreateRestorePoint;
    private bool _isScanSkeletonVisible;
    private bool _isInventorySkeletonVisible = true;
    private bool _isHistorySkeletonVisible = true;
    private bool _hasInventoryLoaded;
    private bool _hasHistoryLoaded;
    private InventoryDetail? _selectedDetail;
    private IReadOnlyList<IgnoredUpdateRow> _ignoredRows = [];
    private bool _canUndoIgnore;
    private IgnoreUndoState? _lastIgnoreAction;
    private bool _isToastVisible;
    private string _toastMessage = string.Empty;

    private sealed record IgnoreUndoState(
        bool WasAdd,
        string TargetKey,
        string? Reason,
        IReadOnlyList<ScanCandidateRow> HiddenScanRows);

    public MainViewModel(
        AppServiceGraph services,
        JsonSettingsStore settingsStore,
        IStartupManager startupManager,
        AppSettings settings,
        Action<Action>? dispatch = null,
        IPrivacyService? privacyService = null,
        IExportService? exportService = null,
        ElevatedOperationRunner? elevationRunner = null,
        IScheduledScanManager? scheduledScanManager = null)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        _scheduledScanManager = scheduledScanManager
            ?? new WindowsTaskSchedulerScanManager(new SystemProcessRunner());
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _dispatch = dispatch ?? (static action => action());
        _privacyService = privacyService ?? services.PrivacyService;
        _exportService = exportService ?? services.ExportService;
        _privilegeChecker = services.PrivilegeChecker;
        _elevation = elevationRunner ?? new ElevatedOperationRunner(
            new ElevatedOperationExecutor(services),
            _privilegeChecker);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<StatusAnnouncement>? StatusAnnouncementRequested;

    public AppSettings Settings => _settings;

    public bool IsAdministrator => _privilegeChecker.IsAdministrator();

    public string PrivilegeText => IsAdministrator
        ? Strings.Get("PrivBadgeAdmin")
        : Strings.Get("PrivBadgeReadOnly");

    public bool IsScanning
    {
        get => _isScanning;
        private set
        {
            if (Set(ref _isScanning, value))
            {
                Raise(nameof(CanScan));
                RefreshScanPresentation();
            }
        }
    }

    public bool IsUpdating
    {
        get => _isUpdating;
        private set
        {
            if (Set(ref _isUpdating, value))
            {
                Raise(nameof(CanScan));
                Raise(nameof(CanCancelUpdate));
                RefreshScanPresentation();
            }
        }
    }

    public bool CanCancelUpdate => IsUpdating;

    public string UpdateStage
    {
        get => _updateStage;
        private set => Set(ref _updateStage, value);
    }

    public string UpdateItemText
    {
        get => _updateItemText;
        private set => Set(ref _updateItemText, value);
    }

    public int UpdatePercent
    {
        get => _updatePercent;
        private set => Set(ref _updatePercent, value);
    }

    public bool IsScanSkeletonVisible
    {
        get => _isScanSkeletonVisible;
        private set => Set(ref _isScanSkeletonVisible, value);
    }

    public bool IsInventorySkeletonVisible
    {
        get => _isInventorySkeletonVisible;
        private set => Set(ref _isInventorySkeletonVisible, value);
    }

    public bool IsHistorySkeletonVisible
    {
        get => _isHistorySkeletonVisible;
        private set => Set(ref _isHistorySkeletonVisible, value);
    }

    public bool CanScan => !IsScanning && !IsUpdating;

    public bool IsNonAdmin => !IsAdministrator;

    public string StatusText
    {
        get => _statusText;
        private set => Set(ref _statusText, value);
    }

    public string TimingsText
    {
        get => _timingsText;
        private set => Set(ref _timingsText, value);
    }

    public IReadOnlyList<ProviderDiagnosticRow> DiagnosticsRows
    {
        get => _diagnosticsRows;
        private set => Set(ref _diagnosticsRows, value);
    }

    public string DiagnosticsSummary
    {
        get => _diagnosticsSummary;
        private set => Set(ref _diagnosticsSummary, value);
    }

    public string ScanStage
    {
        get => _scanStage;
        private set => Set(ref _scanStage, value);
    }

    public int ScanPercent
    {
        get => _scanPercent;
        private set => Set(ref _scanPercent, value);
    }

    public string ScanDevicesText
    {
        get => _scanDevicesText;
        private set => Set(ref _scanDevicesText, value);
    }

    public string ScanSubtitle
    {
        get => _scanSubtitle;
        private set => Set(ref _scanSubtitle, value);
    }

    public string InventorySubtitle
    {
        get => _inventorySubtitle;
        private set => Set(ref _inventorySubtitle, value);
    }

    public int ScanRowCount
    {
        get => _scanRowCount;
        private set => Set(ref _scanRowCount, value);
    }

    public int InventoryRowCount
    {
        get => _inventoryRowCount;
        private set => Set(ref _inventoryRowCount, value);
    }

    public IReadOnlyList<ScanCandidateRow> VisibleScanRows
    {
        get => _visibleScanRows;
        private set => Set(ref _visibleScanRows, value);
    }

    public IReadOnlyList<InventoryRow> VisibleInventoryRows
    {
        get => _visibleInventoryRows;
        private set => Set(ref _visibleInventoryRows, value);
    }

    public IReadOnlyList<HistoryRow> HistoryRows
    {
        get => _historyRows;
        private set => Set(ref _historyRows, value);
    }

    public HistoryDetail? SelectedHistory
    {
        get => _selectedHistory;
        private set => Set(ref _selectedHistory, value);
    }

    public ScanEmptyState EmptyState
    {
        get => _emptyState;
        private set => Set(ref _emptyState, value);
    }

    public StateViewState ScanState
    {
        get => _scanState;
        private set => Set(ref _scanState, value);
    }

    public StateViewState InventoryState
    {
        get => _inventoryState;
        private set => Set(ref _inventoryState, value);
    }

    public StateViewState HistoryState
    {
        get => _historyState;
        private set => Set(ref _historyState, value);
    }

    public string UpdateAllLabel
    {
        get => _updateAllLabel;
        private set => Set(ref _updateAllLabel, value);
    }

    public string UpdateAllTooltip
    {
        get => _updateAllTooltip;
        private set => Set(ref _updateAllTooltip, value);
    }

    public bool CanUpdateAll
    {
        get => _canUpdateAll;
        private set => Set(ref _canUpdateAll, value);
    }

    public bool IsUpdatePlanVisible
    {
        get => _isUpdatePlanVisible;
        private set => Set(ref _isUpdatePlanVisible, value);
    }

    public IReadOnlyList<ScanCandidateRow> UpdatePlanItems
    {
        get => _updatePlanItems;
        private set => Set(ref _updatePlanItems, value);
    }

    public string UpdatePlanSummary
    {
        get => _updatePlanSummary;
        private set => Set(ref _updatePlanSummary, value);
    }

    public string UpdatePlanBackupText
    {
        get => _updatePlanBackupText;
        private set => Set(ref _updatePlanBackupText, value);
    }

    public string UpdatePlanRestorePointText
    {
        get => _updatePlanRestorePointText;
        private set => Set(ref _updatePlanRestorePointText, value);
    }

    public bool UpdatePlanWillCreateBackup
    {
        get => _updatePlanWillCreateBackup;
        private set => Set(ref _updatePlanWillCreateBackup, value);
    }

    public bool UpdatePlanWillCreateRestorePoint
    {
        get => _updatePlanWillCreateRestorePoint;
        private set => Set(ref _updatePlanWillCreateRestorePoint, value);
    }

    public InventoryDetail? SelectedDetail
    {
        get => _selectedDetail;
        private set => Set(ref _selectedDetail, value);
    }

    public IReadOnlyList<IgnoredUpdateRow> IgnoredRows
    {
        get => _ignoredRows;
        private set => Set(ref _ignoredRows, value);
    }

    public bool CanUndoIgnore
    {
        get => _canUndoIgnore;
        private set => Set(ref _canUndoIgnore, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => Set(ref _isToastVisible, value);
    }

    public string ToastMessage
    {
        get => _toastMessage;
        private set => Set(ref _toastMessage, value);
    }

    public void DismissToast() => IsToastVisible = false;

    public void InitializeUiState()
    {
        Raise(nameof(IsAdministrator));
        Raise(nameof(IsNonAdmin));
        Raise(nameof(PrivilegeText));
        if (DiagnosticsSummary.Length == 0)
        {
            DiagnosticsSummary = Strings.Get("DiagnosticsNoScan");
        }
        if (!_hasInventoryLoaded)
        {
            IsInventorySkeletonVisible = true;
        }

        if (!_hasHistoryLoaded)
        {
            IsHistorySkeletonVisible = true;
        }

        RefreshScanPresentation();
        RefreshInventoryPresentation();
        RefreshHistoryPresentation();
    }

    public Task BackgroundScanTask { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Inicializa SQLite (off-thread), histórico e ignorados. Não inicia o scan.
    /// </summary>
    public async Task InitializeDataAsync()
    {
        // Inicialização do SQLite fora do thread da UI: o driver conclui chamadas async
        // de forma síncrona, então sem Task.Run o schema/migrações travariam o primeiro frame.
        await Task.Run(() => _services.Repository.InitializeAsync());
        await LoadHistoryAsync();
        await LoadIgnoredAsync();
        AppLog.Info("ui.init", "Estado inicial carregado.");
    }

    /// <summary>
    /// Dispara o auto-scan (ou apenas o inventário) em background, sem bloquear a UI.
    /// </summary>
    public void StartBackgroundScan()
    {
        BackgroundScanTask = _settings.AutoScanOnStartup
            ? RunScanAsync(_settings.RankingPolicy)
            : LoadInventoryOnlyAsync();
    }

    public async Task InitializeAsync()
    {
        await InitializeDataAsync();
        StartBackgroundScan();
    }

    public void SetScanFilter(ScanFilterKind kind)
    {
        _filters.Filter = kind;
        RefreshScanPresentation();
    }

    public void SetScanFilterFromFlags(bool drivers, bool games, bool essential, bool optional) =>
        SetScanFilter(
            drivers ? ScanFilterKind.Drivers :
            games ? ScanFilterKind.Games :
            essential ? ScanFilterKind.Essential :
            optional ? ScanFilterKind.Optional : ScanFilterKind.All);

    public void SetInventoryFilter(string search, bool faultyOnly)
    {
        _filters.InventorySearch = search ?? string.Empty;
        _filters.FaultyOnly = faultyOnly;
        RefreshInventoryPresentation();
    }

    public void SetHistoryFilter(string search, string? statusTag)
    {
        _historyFilters.DeviceSearch = search ?? string.Empty;
        _historyFilters.Status = Enum.TryParse<OperationStatus>(statusTag, ignoreCase: true, out OperationStatus parsed)
            ? parsed
            : null;
        RefreshHistoryPresentation();
    }

    public void SelectHistory(HistoryRow? row)
    {
        SelectedHistory = row is null ? null : HistoryDetail.FromEntry(row.Entry);
    }

    public void SelectInventory(InventoryRow? row)
    {
        if (row is null)
        {
            SelectedDetail = null;
            return;
        }

        Device device = row.Item.Device;
        InstalledDriver? driver = row.Item.InstalledDriver;

        SelectedDetail = new InventoryDetail(
            Name: device.Name,
            Manufacturer: Strings.Format("DetailManufacturer", device.Manufacturer ?? "-"),
            Version: Strings.Format("DetailVersion", driver?.DriverVersion ?? "-"),
            Date: Strings.Format(
                "DetailDate",
                driver?.DriverDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-"),
            Inf: Strings.Format("DetailInf", driver?.InfName ?? "-"),
            HardwareIds: device.HardwareIds.Count > 0
                ? string.Join(Environment.NewLine, device.HardwareIds)
                : Strings.Get("NoHardwareIds"));
    }

    public void CancelScan() => _scanCancellation?.Cancel();

    public Task RunScanAsync(string rankingPolicy) => RunScanAsync(rankingPolicy, forceRefresh: false);

    public async Task RunScanAsync(string rankingPolicy, bool forceRefresh)
    {
        _scanError = string.Empty;
        IsScanning = true;
        StatusText = Strings.Get("InventoryLoading");
        TimingsText = string.Empty;

        try
        {
            if (forceRefresh)
            {
                await Task.Run(() => _services.Repository.ClearCacheAsync());
            }

            RankingPolicy policy = string.Equals(rankingPolicy, "LatestFirst", StringComparison.OrdinalIgnoreCase)
                ? RankingPolicy.LatestFirst
                : RankingPolicy.StabilityFirst;

            int nextProgressMilestone = 25;
            var progress = new InlineProgress<ScanProgress>(p => _dispatch(() =>
            {
                ScanStage = p.Stage;
                ScanPercent = p.Percentage;
                ScanDevicesText = p.TotalDevices > 0
                    ? Strings.Format("ScanProgressWithDevices", p.Percentage, p.TotalDevices)
                    : Strings.Format("ScanProgressPercent", p.Percentage);
                if (p.Percentage >= nextProgressMilestone && p.Percentage < 100)
                {
                    nextProgressMilestone = Math.Min(100, ((p.Percentage / 25) + 1) * 25);
                    AnnounceStatus(ScanDevicesText, StatusAnnouncementKind.Progress, "scan.progress");
                }
            }));

            IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
                new ScanSourceOptions(
                    OnlineWua: _settings.OnlineWua,
                    IncludeCatalog: _settings.IncludeCatalog,
                    IncludeGames: true),
                _services.Repository);

            _scanCancellation?.Dispose();
            _scanCancellation = new CancellationTokenSource();

            var stopwatch = Stopwatch.StartNew();
            ScanCoordinatorResult result = await _services.ScanCoordinator.ScanAsync(
                providers,
                policy,
                progress,
                partial => _dispatch(() => ApplyCoordinatorSnapshot(partial)),
                _scanCancellation.Token);

            ApplyCoordinatorSnapshot(result);
            stopwatch.Stop();
            TimingsText = result.Timings?.FormatInline() ?? string.Empty;
            ApplyDiagnosticTimings(result.Timings);

            int essential = _allScanRows.Count(static r => !r.IsOptional);
            int optional = _allScanRows.Count(static r => r.IsOptional);
            ScanSubtitle = Strings.Format(
                "ScanSubtitle",
                DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                essential,
                optional);
            StatusText = Strings.Format("ScanCompleted", _allScanRows.Count);
            RefreshScanPresentation();
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "scan.completed");
        }
        catch (OperationCanceledException)
        {
            StatusText = Strings.Get("ScanCancelled");
            AppLog.Info("ui.scan", Strings.Get("LogScanCancelled"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Cancelled, "scan.cancelled");
        }
        catch (Exception ex)
        {
            AppLog.Error("ui.scan", Strings.Get("LogScanFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpScan"));
            _scanError = StatusText;
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "scan.failed");
        }
        finally
        {
            IsScanning = false;
            IsInventorySkeletonVisible = false;
            RefreshScanPresentation();
        }
    }

    internal void ApplyDiagnosticTimings(ScanTimings? timings)
    {
        DiagnosticsRows = ProviderDiagnosticRow.FromTimings(timings);
        DiagnosticsSummary = timings is null
            ? Strings.Get("DiagnosticsNoScan")
            : Strings.Format("DiagnosticsSummary", timings.HardwareMs, timings.TotalMs);
    }

    private void AnnounceStatus(string message, StatusAnnouncementKind kind, string activityId) =>
        StatusAnnouncementRequested?.Invoke(this, new StatusAnnouncement(message, kind, activityId));

    public Task LoadInventoryOnlyAsync() => LoadInventoryAsync(forceRefresh: false);

    public Task RefreshInventoryAsync() => LoadInventoryAsync(forceRefresh: true);

    private async Task LoadInventoryAsync(bool forceRefresh)
    {
        IsInventorySkeletonVisible = !_hasInventoryLoaded;
        RefreshInventoryPresentation();
        try
        {
            StatusText = Strings.Get("InventoryLoading");
            IReadOnlyList<DeviceInventoryItem> inventory = forceRefresh && _services.Scanner is ICachedHardwareScanner cachedScanner
                ? await cachedScanner.RefreshAsync()
                : await _services.Scanner.ScanAsync();
            _inventoryError = string.Empty;
            BindInventory(inventory);
            StatusText = Strings.Format("InventoryLoaded", inventory.Count);
        }
        catch (Exception ex)
        {
            AppLog.Error("ui.inventory", Strings.Get("LogInventoryFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpLoadInventory"));
            _inventoryError = StatusText;
        }
        finally
        {
            IsInventorySkeletonVisible = false;
            RefreshInventoryPresentation();
        }
    }

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    public void CancelUpdate() => _updateCancellation?.Cancel();

    public async Task ApplyCandidateAsync(ScanCandidateRow row)
    {
        if (IsUpdating)
        {
            return;
        }

        StatusText = Strings.Format("ApplyingItem", row.Title);
        CancellationTokenSource cancellation = BeginUpdate(Strings.Get("UpdatePhaseBackup"));
        ElevationResult? result = null;
        bool cancelled = false;

        try
        {
            var request = new ElevatedOperationRequest(
                ElevatedOperationKind.ApplyCandidate,
                DryRun: false,
                CreateRestorePoint: _settings.CreateRestorePoint,
                CandidateJson: JsonSerializer.Serialize(row.Candidate, ElevationJson.Options));

            result = await _elevation.RunAsync(
                request,
                new InlineProgress<InstallProgress>(ApplyUpdateProgress),
                cancellation.Token);
            StatusText = OperationErrorPresenter.ToMessage(result);
            await LoadHistoryAsync();
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            HandleUpdateCancelled();
        }
        finally
        {
            FinishUpdate();
        }

        if (!cancelled && result?.Succeeded == true)
        {
            await RunScanAsync(_settings.RankingPolicy);
        }
    }

    /// <summary>
    /// Monta o plano do "Atualizar Todos" (dry-run na UI): lista itens, versões e
    /// proteções antes de qualquer elevação/instalação. Não executa nada.
    /// </summary>
    public bool OpenUpdateAllPlan()
    {
        if (IsUpdating)
        {
            return false;
        }

        List<ScanCandidateRow> targets = BuildUpdateTargets();
        if (targets.Count == 0)
        {
            return false;
        }

        bool willBackup = targets.Any(static r =>
            !string.IsNullOrWhiteSpace(r.Candidate.InventoryItem?.InstalledDriver?.InfName));
        bool willCreateRestorePoint = _settings.CreateRestorePoint;

        UpdatePlanItems = targets;
        UpdatePlanWillCreateBackup = willBackup;
        UpdatePlanWillCreateRestorePoint = willCreateRestorePoint;
        UpdatePlanBackupText = willBackup
            ? Strings.Get("UpdatePlanBackupYes")
            : Strings.Get("UpdatePlanBackupNo");
        UpdatePlanRestorePointText = willCreateRestorePoint
            ? Strings.Get("UpdatePlanRestorePointYes")
            : Strings.Get("UpdatePlanRestorePointNo");
        UpdatePlanSummary = Strings.Format("UpdatePlanSummary", targets.Count);
        StatusText = UpdatePlanSummary;
        IsUpdatePlanVisible = true;
        AnnounceStatus(UpdatePlanSummary, StatusAnnouncementKind.Progress, "update.plan.opened");
        return true;
    }

    /// <summary>
    /// Fecha o plano sem instalar nada.
    /// </summary>
    public void CancelUpdatePlan()
    {
        if (!IsUpdatePlanVisible)
        {
            return;
        }

        IsUpdatePlanVisible = false;
        UpdatePlanItems = [];
        StatusText = Strings.Get("UpdatePlanCancelled");
        AnnounceStatus(StatusText, StatusAnnouncementKind.Cancelled, "update.plan.cancelled");
    }

    /// <summary>
    /// Confirma o plano exibido e só então inicia a atualização em lote.
    /// </summary>
    public async Task ConfirmUpdateAllAsync()
    {
        if (!IsUpdatePlanVisible || IsUpdating)
        {
            return;
        }

        List<ScanCandidateRow> targets = UpdatePlanItems.ToList();
        IsUpdatePlanVisible = false;
        UpdatePlanItems = [];
        if (targets.Count == 0)
        {
            return;
        }

        await ExecuteUpdateAllAsync(targets);
    }

    public Task UpdateAllAsync()
    {
        if (IsUpdating)
        {
            return Task.CompletedTask;
        }

        List<ScanCandidateRow> targets = BuildUpdateTargets();
        if (targets.Count == 0)
        {
            return Task.CompletedTask;
        }

        return ExecuteUpdateAllAsync(targets);
    }

    private List<ScanCandidateRow> BuildUpdateTargets() => (_settings.IncludeOptionalInUpdateAll
        ? _allScanRows
        : _allScanRows.Where(static r => !r.IsOptional)).ToList();

    private async Task ExecuteUpdateAllAsync(IReadOnlyList<ScanCandidateRow> targets)
    {
        CanUpdateAll = false;
        StatusText = Strings.Format("UpdatingManyElevated", targets.Count);
        CancellationTokenSource cancellation = BeginUpdate(Strings.Get("UpdatePhaseBackup"));
        ElevationResult? result = null;
        bool cancelled = false;

        try
        {
            var request = new ElevatedOperationRequest(
                ElevatedOperationKind.ApplyCandidates,
                DryRun: false,
                CreateRestorePoint: _settings.CreateRestorePoint,
                CandidatesJson: JsonSerializer.Serialize(
                    targets.Select(static r => r.Candidate).ToList(),
                    ElevationJson.Options));

            result = await _elevation.RunAsync(
                request,
                new InlineProgress<InstallProgress>(ApplyUpdateProgress),
                cancellation.Token);
            StatusText = OperationErrorPresenter.ToMessage(result);
            await LoadHistoryAsync();
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            HandleUpdateCancelled();
        }
        finally
        {
            FinishUpdate();
        }

        if (!cancelled)
        {
            await RunScanAsync(_settings.RankingPolicy);
        }
    }

    private CancellationTokenSource BeginUpdate(string initialStage)
    {
        _updateCancellation?.Dispose();
        _updateCancellation = new CancellationTokenSource();
        _lastAnnouncedPhase = null;
        _lastAnnouncedItem = 0;
        UpdateStage = initialStage;
        UpdateItemText = string.Empty;
        UpdatePercent = 0;
        IsUpdating = true;
        return _updateCancellation;
    }

    private void ApplyUpdateProgress(InstallProgress progress)
    {
        _dispatch(() =>
        {
            UpdateStage = PhaseLabel(progress.Phase);
            UpdateItemText = progress.TotalItems > 1
                ? Strings.Format("UpdateProgressMultiItem", progress.ItemIndex, progress.TotalItems)
                : progress.Message;
            UpdatePercent = progress.Percentage;
            StatusText = UpdateItemText;

            if (_lastAnnouncedPhase != progress.Phase || _lastAnnouncedItem != progress.ItemIndex)
            {
                _lastAnnouncedPhase = progress.Phase;
                _lastAnnouncedItem = progress.ItemIndex;
                AnnounceStatus(
                    $"{UpdateStage} · {UpdateItemText}",
                    StatusAnnouncementKind.Progress,
                    "update.progress");
            }
        });
    }

    private static string PhaseLabel(InstallPhase phase) => phase switch
    {
        InstallPhase.Backup => Strings.Get("UpdatePhaseBackup"),
        InstallPhase.Download => Strings.Get("UpdatePhaseDownload"),
        InstallPhase.Validation => Strings.Get("UpdatePhaseValidation"),
        InstallPhase.Installation => Strings.Get("UpdatePhaseInstallation"),
        _ => phase.ToString()
    };

    private void HandleUpdateCancelled()
    {
        StatusText = Strings.Get("UpdateCancelled");
        AppLog.Info("ui.update", Strings.Get("LogUpdateCancelled"));
        AnnounceStatus(StatusText, StatusAnnouncementKind.Cancelled, "update.cancelled");
    }

    private void FinishUpdate()
    {
        _updateCancellation?.Dispose();
        _updateCancellation = null;
        IsUpdating = false;
        UpdateStage = string.Empty;
        UpdateItemText = string.Empty;
        UpdatePercent = 0;
    }

    public async Task BackupDeviceAsync(InventoryRow row)
    {
        StatusText = Strings.Get("ExportingDriver");
        var request = new ElevatedOperationRequest(
            ElevatedOperationKind.BackupDevice,
            CreateRestorePoint: _settings.CreateRestorePoint,
            DeviceId: row.Item.Device.DeviceId);

        ElevationResult result = await _elevation.RunAsync(request);
        StatusText = OperationErrorPresenter.ToMessage(result);
    }

    public async Task BackupAllAsync()
    {
        StatusText = Strings.Get("ExportingAllDrivers");
        var request = new ElevatedOperationRequest(
            ElevatedOperationKind.BackupAll,
            CreateRestorePoint: _settings.CreateRestorePoint);

        ElevationResult result = await _elevation.RunAsync(request);
        StatusText = OperationErrorPresenter.ToMessage(result);
    }

    public async Task CreateRestorePointAsync()
    {
        StatusText = Strings.Get("CreatingRestorePoint");
        var request = new ElevatedOperationRequest(
            ElevatedOperationKind.CreateRestorePoint,
            CreateRestorePoint: true,
            Description: Strings.Get("RestorePointDescription"));

        ElevationResult result = await _elevation.RunAsync(request);
        StatusText = OperationErrorPresenter.ToMessage(result);
    }

    public async Task RollbackAsync(long historyId)
    {
        StatusText = Strings.Get("RollingBack");
        var request = new ElevatedOperationRequest(
            ElevatedOperationKind.Rollback,
            DryRun: false,
            HistoryId: historyId);

        ElevationResult result = await _elevation.RunAsync(request);
        StatusText = OperationErrorPresenter.ToMessage(result);
        await LoadHistoryAsync();
    }

    public async Task ChangeThemeAsync(string theme)
    {
        string preference = ThemeManager.NormalizePreference(theme);
        ThemeManager.ApplyTheme(preference);
        _settings = _settings with { Theme = preference };
        await _settingsStore.SaveAsync(_settings);
        StatusText = preference switch
        {
            ThemeManager.LightPreference => Strings.Get("ThemeChangedLight"),
            ThemeManager.SystemPreference => Strings.Get("ThemeChangedSystem"),
            _ => Strings.Get("ThemeChangedDark")
        };
    }

    public Task SaveSettingsFromUiAsync(
        bool startWithWindows,
        bool autoScan,
        bool autoBackup,
        bool includeOptional,
        bool onlineWua,
        bool includeCatalog,
        bool scheduledScan = false) =>
        SaveSettingsAsync(_settings with
        {
            StartWithWindows = startWithWindows,
            AutoScanOnStartup = autoScan,
            AutoBackupBeforeUpdate = autoBackup,
            CreateRestorePoint = autoBackup,
            IncludeOptionalInUpdateAll = includeOptional,
            OnlineWua = onlineWua,
            IncludeCatalog = includeCatalog,
            ScheduledScanEnabled = scheduledScan
        });

    public async Task SaveSettingsAsync(AppSettings settings)
    {
        bool scheduleChanged = settings.ScheduledScanEnabled != _settings.ScheduledScanEnabled;
        if (scheduleChanged)
        {
            await _scheduledScanManager.SetEnabledAsync(settings.ScheduledScanEnabled);
        }

        _settings = settings;
        _startupManager.SetEnabled(settings.StartWithWindows);
        await _settingsStore.SaveAsync(_settings);
        RefreshScanPresentation();
        StatusText = Strings.Get("SettingsSaved");
    }

    public async Task<string?> ExportPrivacyDataAsync()
    {
        StatusText = Strings.Get("PrivacyExporting");
        try
        {
            string path = await _privacyService.ExportAsync();
            StatusText = Strings.Format("PrivacyExported", path);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "privacy.export");
            return path;
        }
        catch (Exception ex)
        {
            AppLog.Error("privacy.export", Strings.Get("LogPrivacyFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpPrivacy"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "privacy.export.failed");
            return null;
        }
    }

    public async Task<string?> ExportInventoryDataAsync(ExportFormat format)
    {
        StatusText = Strings.Get("ExportingData");
        try
        {
            IReadOnlyList<DeviceInventoryItem> items = _allInventoryItems.Count > 0
                ? _allInventoryItems
                : await _services.Scanner.ScanAsync();
            string path = await _exportService.ExportInventoryAsync(items, format);
            StatusText = Strings.Format("ExportCompleted", path);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "inventory.export");
            return path;
        }
        catch (Exception ex)
        {
            AppLog.Error("inventory.export", Strings.Get("LogExportFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpExportInventory"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "inventory.export.failed");
            return null;
        }
    }

    public async Task<string?> ExportHistoryDataAsync(ExportFormat format)
    {
        StatusText = Strings.Get("ExportingData");
        try
        {
            IReadOnlyList<UpdateHistoryEntry> entries = await _services.Repository.GetHistoryAsync(int.MaxValue);
            string path = await _exportService.ExportHistoryAsync(entries, format);
            StatusText = Strings.Format("ExportCompleted", path);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "history.export");
            return path;
        }
        catch (Exception ex)
        {
            AppLog.Error("history.export", Strings.Get("LogExportFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpExportHistory"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "history.export.failed");
            return null;
        }
    }

    public async Task<bool> ErasePrivacyDataAsync(bool includeBackups)
    {
        StatusText = Strings.Get("PrivacyErasing");
        try
        {
            PrivacyEraseResult result = await _privacyService.EraseAsync(includeBackups);
            if (!result.Succeeded)
            {
                StatusText = Strings.Format("PrivacyEraseFailed", result.Errors.Count);
                AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "privacy.erase.failed");
                return false;
            }

            _allHistoryRows = [];
            HistoryRows = [];
            SelectedHistory = null;
            IgnoredRows = [];
            _hasHistoryLoaded = true;
            _historyError = string.Empty;
            IsHistorySkeletonVisible = false;
            RefreshHistoryPresentation();
            _lastIgnoreAction = null;
            CanUndoIgnore = false;
            StatusText = Strings.Get("PrivacyErased");
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "privacy.erase");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("privacy.erase", Strings.Get("LogPrivacyFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpPrivacy"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "privacy.erase.failed");
            return false;
        }
    }

    public async Task<RetentionCleanupResult?> CleanupRetentionAsync(
        int cacheRetentionDays,
        int temporaryDownloadRetentionDays,
        int maxBackups)
    {
        StatusText = Strings.Get("RetentionCleaning");
        try
        {
            RetentionPolicy policy = new RetentionPolicy(
                cacheRetentionDays,
                temporaryDownloadRetentionDays,
                maxBackups).Normalize();

            _settings = _settings with
            {
                CacheRetentionDays = policy.CacheRetentionDays,
                TemporaryDownloadRetentionDays = policy.TemporaryDownloadRetentionDays,
                MaxBackups = policy.MaxBackups
            };
            await _settingsStore.SaveAsync(_settings);

            RetentionCleanupResult result = await _services.RetentionCleanupService.CleanupAsync(policy);
            if (!result.Succeeded)
            {
                StatusText = Strings.Format("RetentionCleanupPartial", result.TotalRemoved, result.Errors.Count);
                AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "retention.cleanup.partial");
                return result;
            }

            StatusText = Strings.Format(
                "RetentionCleaned",
                result.TotalRemoved,
                result.ExpiredCacheEntriesRemoved,
                result.ExpiredBackupsRemoved,
                result.TemporaryDownloadEntriesRemoved);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "retention.cleanup");
            return result;
        }
        catch (Exception ex)
        {
            AppLog.Error("retention.cleanup", Strings.Get("LogRetentionFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpRetention"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "retention.cleanup.failed");
            return null;
        }
    }

    public async Task LoadIgnoredAsync()
    {
        try
        {
            IReadOnlyList<IgnoredUpdate> items = await Task.Run(
                () => _services.Repository.GetIgnoredAsync());
            IgnoredRows = items.Select(IgnoredUpdateRow.FromIgnored).ToList();
        }
        catch (Exception ex)
        {
            AppLog.Error("ignore.list", Strings.Get("LogIgnoreFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpIgnore"));
        }
    }

    public async Task<bool> AddIgnoredAsync(string targetKey, string? reason = null)
    {
        string key = targetKey?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText = Strings.Get("IgnoreKeyRequired");
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.add.invalid");
            return false;
        }

        string? normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        try
        {
            await _services.Repository.AddIgnoreAsync(key, normalizedReason);
            _lastIgnoreAction = new IgnoreUndoState(WasAdd: true, key, normalizedReason, []);
            CanUndoIgnore = true;
            await LoadIgnoredAsync();
            StatusText = Strings.Format("IgnoreAdded", key);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "ignore.add");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("ignore.add", Strings.Get("LogIgnoreFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpIgnore"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.add.failed");
            return false;
        }
    }

    public async Task<bool> RemoveIgnoredAsync(string targetKey)
    {
        string key = targetKey?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        IgnoredUpdateRow? existing = IgnoredRows.FirstOrDefault(
            row => string.Equals(row.TargetKey, key, StringComparison.OrdinalIgnoreCase));
        string persistedKey = existing?.TargetKey ?? key;
        string? reason = existing?.Item.Reason;

        try
        {
            bool removed = await _services.Repository.RemoveIgnoreAsync(persistedKey);
            if (!removed)
            {
                StatusText = Strings.Format("IgnoreNotFound", key);
                AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.remove.not-found");
                return false;
            }

            _lastIgnoreAction = new IgnoreUndoState(WasAdd: false, persistedKey, reason, []);
            CanUndoIgnore = true;
            await LoadIgnoredAsync();
            StatusText = Strings.Format("IgnoreRemoved", persistedKey);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "ignore.remove");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("ignore.remove", Strings.Get("LogIgnoreFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpIgnore"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.remove.failed");
            return false;
        }
    }

    public async Task<bool> IgnoreScanRowAsync(ScanCandidateRow row, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        string key = row.PackageId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText = Strings.Get("IgnoreKeyRequired");
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.add.invalid");
            return false;
        }

        string? normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        try
        {
            await _services.Repository.AddIgnoreAsync(key, normalizedReason);
            List<ScanCandidateRow> hidden = _allScanRows
                .Where(r => string.Equals(r.PackageId, key, StringComparison.OrdinalIgnoreCase))
                .ToList();
            _allScanRows.RemoveAll(r => string.Equals(r.PackageId, key, StringComparison.OrdinalIgnoreCase));
            _lastIgnoreAction = new IgnoreUndoState(WasAdd: true, key, normalizedReason, hidden);
            CanUndoIgnore = true;
            await LoadIgnoredAsync();
            ScanRowCount = _allScanRows.Count;
            RefreshScanPresentation();
            ToastMessage = Strings.Format("UpdateIgnoredToast", row.Title);
            IsToastVisible = true;
            StatusText = Strings.Format("IgnoreAdded", key);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "ignore.add");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("ignore.add", Strings.Get("LogIgnoreFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpIgnore"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.add.failed");
            return false;
        }
    }

    public async Task<bool> UndoLastIgnoreAsync()
    {
        IgnoreUndoState? state = _lastIgnoreAction;
        if (state is null)
        {
            StatusText = Strings.Get("IgnoreUndoUnavailable");
            return false;
        }

        try
        {
            if (state.WasAdd)
            {
                await _services.Repository.RemoveIgnoreAsync(state.TargetKey);
                if (state.HiddenScanRows.Count > 0)
                {
                    RestoreScanRows(state.HiddenScanRows);
                }
            }
            else
            {
                await _services.Repository.AddIgnoreAsync(state.TargetKey, state.Reason);
            }

            _lastIgnoreAction = null;
            CanUndoIgnore = false;
            IsToastVisible = false;
            await LoadIgnoredAsync();
            StatusText = state.WasAdd
                ? Strings.Format("IgnoreUndoAdded", state.TargetKey)
                : Strings.Format("IgnoreUndoRemoved", state.TargetKey);
            AnnounceStatus(StatusText, StatusAnnouncementKind.Completed, "ignore.undo");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("ignore.undo", Strings.Get("LogIgnoreFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpIgnore"));
            AnnounceStatus(StatusText, StatusAnnouncementKind.Error, "ignore.undo.failed");
            return false;
        }
    }

    private void RestoreScanRows(IReadOnlyList<ScanCandidateRow> rows)
    {
        foreach (ScanCandidateRow row in rows)
        {
            bool exists = _allScanRows.Any(r =>
                string.Equals(r.PackageId, row.PackageId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(
                    r.Candidate.InventoryItem?.Device.DeviceId ?? string.Empty,
                    row.Candidate.InventoryItem?.Device.DeviceId ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                _allScanRows.Add(row);
            }
        }

        ScanRowCount = _allScanRows.Count;
        RefreshScanPresentation();
    }

    public async Task LoadHistoryAsync()
    {
        IsHistorySkeletonVisible = !_hasHistoryLoaded;
        RefreshHistoryPresentation();
        try
        {
            IReadOnlyList<UpdateHistoryEntry> entries = await Task.Run(
                () => _services.Repository.GetHistoryAsync(50));
            _allHistoryRows = entries.Select(HistoryRow.FromEntry).ToList();
            _hasHistoryLoaded = true;
            _historyError = string.Empty;
        }
        catch (Exception ex)
        {
            AppLog.Error("ui.history", Strings.Get("LogHistoryFailed"), ex);
            StatusText = UserErrorMapper.ToUserMessage(ex, Strings.Get("OpLoadHistory"));
            _historyError = StatusText;
        }
        finally
        {
            IsHistorySkeletonVisible = false;
            RefreshHistoryPresentation();
        }
    }

    internal void ApplyCoordinatorSnapshot(ScanCoordinatorResult snapshot)
    {
        if (snapshot.Inventory.Count > 0)
        {
            BindInventory(snapshot.Inventory);
        }

        _allScanRows = snapshot.Candidates
            .GroupBy(
                static c => c.InventoryItem?.Device.DeviceId ?? c.Package.PackageId,
                StringComparer.OrdinalIgnoreCase)
            .Select(static g => ScanCandidateRow.FromCandidate(g.First()))
            .ToList();

        ScanRowCount = _allScanRows.Count;
        RefreshScanPresentation();
    }

    internal void BindInventory(IReadOnlyList<DeviceInventoryItem> inventory)
    {
        string signature = ComputeInventorySignature(inventory);
        if (_hasInventoryLoaded && string.Equals(_inventorySignature, signature, StringComparison.Ordinal))
        {
            return;
        }

        _inventorySignature = signature;
        _allInventoryItems = inventory;
        _allInventoryRows = inventory.Select(InventoryRow.FromItem).ToList();
        _hasInventoryLoaded = true;
        IsInventorySkeletonVisible = false;
        InventoryRowCount = _allInventoryRows.Count;

        int faulty = _allInventoryRows.Count(static r => !r.IsHealthy);
        InventorySubtitle = Strings.Format("InventorySubtitle", _allInventoryRows.Count, faulty);
        RefreshInventoryPresentation();
    }

    private static string ComputeInventorySignature(IReadOnlyList<DeviceInventoryItem> inventory)
    {
        var builder = new StringBuilder(inventory.Count * 64 + 16);
        builder.Append(inventory.Count).Append('|');
        foreach (DeviceInventoryItem item in inventory)
        {
            Device device = item.Device;
            builder.Append(device.DeviceId).Append('\u001f')
                .Append(device.Name).Append('\u001f')
                .Append(device.Manufacturer).Append('\u001f')
                .Append(device.DeviceClass).Append('\u001f')
                .Append(device.Status).Append('\u001f')
                .Append(device.ConfigManagerErrorCode).Append('\u001f')
                .Append(string.Join(',', device.HardwareIds)).Append('\u001f')
                .Append(string.Join(',', device.CompatibleIds)).Append('\u001f');

            InstalledDriver? driver = item.InstalledDriver;
            builder.Append(driver?.DriverVersion).Append('\u001f')
                .Append(driver?.DriverDate).Append('\u001f')
                .Append(driver?.ProviderName).Append('\u001f')
                .Append(driver?.InfName).Append('\u001f')
                .Append(driver?.IsSigned).Append('\u001e');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{inventory.Count}:{Convert.ToHexString(hash)}");
    }

    private void RefreshScanPresentation()
    {
        IReadOnlyList<ScanCandidateRow> filtered = _filters.VisibleScanRows(_allScanRows);
        VisibleScanRows = filtered;

        bool skeletonVisible = IsScanning && _allScanRows.Count == 0;
        IsScanSkeletonVisible = skeletonVisible;

        int updateAllCount = ScanFilterState.CountForUpdateAll(_allScanRows, _settings.IncludeOptionalInUpdateAll);
        UpdateAllLabel = Strings.Format("UpdateAllButton", updateAllCount);
        CanUpdateAll = !IsScanning && !IsUpdating && updateAllCount > 0;
        UpdateAllTooltip = _filters.BuildUpdateAllTooltip(
            updateAllCount,
            _allScanRows.Count,
            IsScanning,
            IsAdministrator);
        EmptyState = skeletonVisible
            ? new ScanEmptyState(false, string.Empty, string.Empty)
            : _filters.BuildEmptyState(filtered.Count, _allScanRows.Count, IsScanning);

        if (skeletonVisible)
        {
            ScanState = StateViewState.Loading(
                Strings.Get("EmptyScanningTitle"),
                Strings.Get("EmptyScanningDescription"));
        }
        else if (_scanError.Length > 0)
        {
            ScanState = StateViewState.Error(Strings.Get("ScanErrorTitle"), _scanError);
        }
        else if (EmptyState.IsVisible)
        {
            ScanState = StateViewState.Empty(EmptyState.Title, EmptyState.Description);
        }
        else
        {
            ScanState = StateViewState.Hidden;
        }
    }

    private void RefreshInventoryPresentation()
    {
        IReadOnlyList<InventoryRow> filtered = _filters.VisibleInventoryRows(_allInventoryRows);
        VisibleInventoryRows = filtered;

        if (IsInventorySkeletonVisible)
        {
            InventoryState = StateViewState.Loading(
                Strings.Get("InventoryLoadingTitle"),
                Strings.Get("InventoryLoadingDescription"));
        }
        else if (_inventoryError.Length > 0)
        {
            InventoryState = StateViewState.Error(Strings.Get("InventoryErrorTitle"), _inventoryError);
        }
        else if (filtered.Count > 0)
        {
            InventoryState = StateViewState.Hidden;
        }
        else if (_allInventoryRows.Count == 0)
        {
            InventoryState = StateViewState.Empty(
                Strings.Get("EmptyInventoryTitle"),
                Strings.Get("EmptyInventoryDescription"));
        }
        else
        {
            InventoryState = StateViewState.Empty(
                Strings.Get("EmptyInventoryFilteredTitle"),
                Strings.Get("EmptyInventoryFilteredDescription"));
        }
    }

    private void RefreshHistoryPresentation()
    {
        IReadOnlyList<HistoryRow> filtered = _historyFilters.VisibleHistoryRows(_allHistoryRows);
        HistoryRows = filtered;

        if (IsHistorySkeletonVisible)
        {
            HistoryState = StateViewState.Loading(
                Strings.Get("HistoryLoadingTitle"),
                Strings.Get("HistoryLoadingDescription"));
        }
        else if (_historyError.Length > 0)
        {
            HistoryState = StateViewState.Error(Strings.Get("HistoryErrorTitle"), _historyError);
        }
        else if (_allHistoryRows.Count == 0)
        {
            HistoryState = StateViewState.Empty(
                Strings.Get("EmptyHistoryTitle"),
                Strings.Get("EmptyHistoryDescription"));
        }
        else if (filtered.Count == 0)
        {
            HistoryState = StateViewState.Empty(
                Strings.Get("EmptyHistoryFilteredTitle"),
                Strings.Get("EmptyHistoryFilteredDescription"));
        }
        else
        {
            HistoryState = StateViewState.Hidden;
        }
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Raise(propertyName);
        return true;
    }

    private void Raise(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
