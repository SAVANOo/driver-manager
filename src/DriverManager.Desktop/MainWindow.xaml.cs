using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DriverManager.Core.Composition;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Observability;
using DriverManager.Core.Presentation;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.Accessibility;
using DriverManager.Desktop.Infrastructure;
using DriverManager.Desktop.Themes;
using DriverManager.Desktop.ViewModels;
namespace DriverManager.Desktop;
public partial class MainWindow : Window
{
    private readonly AppServiceGraph _services;
    private readonly MainViewModel _vm;
    private readonly IStartupManager _startupManager;
    private const int WmDeviceChange = 0x0219;
    private const int WmSettingChange = 0x001A;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(8) };
    private bool _isInitializingControls = true;
    public static RoutedCommand ScanNowCommand { get; } = new();
    public static RoutedCommand CancelScanCommand { get; } = new();
    public MainWindow(AppServiceGraph services, MainViewModel vm, IStartupManager startupManager)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        _startupManager = startupManager ?? throw new ArgumentNullException(nameof(startupManager));
        InitializeComponent();
        SplashLoadingText.Text = Strings.Get("SplashLoading");
        FitInitialSizeToWorkArea();
        DataContext = _vm;
        InitializeControlsFromSettings();
        CommandBindings.Add(new CommandBinding(ScanNowCommand, (_, _) => _ = ExecuteScanAsync()));
        CommandBindings.Add(new CommandBinding(CancelScanCommand, (_, _) =>
        {
            if (_vm.IsUpdatePlanVisible)
            {
                _vm.CancelUpdatePlan();
                return;
            }

            _vm.CancelScan();
            _vm.CancelUpdate();
        }));
        _vm.PropertyChanged += OnViewModelPropertyChanged;
        _vm.StatusAnnouncementRequested += OnStatusAnnouncementRequested;
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            _vm.DismissToast();
        };
        _vm.InitializeUiState();
        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => _ = StartStartupAsync();
    }

    private async Task StartStartupAsync()
    {
        var splashClock = Stopwatch.StartNew();
        SplashLoader.Start();

        // SQLite/histórico/ignorados carregam em background enquanto o splash fica visível.
        Task dataTask = _vm.InitializeDataAsync();
        await Dispatcher.Yield(DispatcherPriority.Render);

        TimeSpan closeDelay = SplashSchedule.CloseDelayAfter(splashClock.Elapsed);
        if (closeDelay > TimeSpan.Zero)
        {
            await Task.Delay(closeDelay);
        }

        SplashLoader.Stop();
        SplashOverlay.Visibility = Visibility.Collapsed;
        splashClock.Stop();
        AppLog.Info(
            "desktop.splash",
            "Splash exibido.",
            new Dictionary<string, object?>
            {
                ["visibleMs"] = (int)splashClock.Elapsed.TotalMilliseconds,
                ["withinBudget"] = SplashSchedule.IsWithinBudget(splashClock.Elapsed)
            });

        try
        {
            await dataTask;
        }
        catch (Exception ex)
        {
            AppLog.Error("ui.init", Strings.Get("LogInitFailed"), ex);
        }

        // Só depois do splash o scan começa, em background e sem bloquear a UI.
        _vm.StartBackgroundScan();
    }
    // TYPE-05: em 150% num monitor 1080p o tamanho padrão (740 DIP) excede a área útil.
    // Ajusta apenas o tamanho inicial, respeitando os mínimos usados nos testes de layout.
    private void FitInitialSizeToWorkArea()
    {
        Rect area = SystemParameters.WorkArea;
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }

        Width = Math.Min(Width, Math.Max(MinWidth, area.Width));
        Height = Math.Min(Height, Math.Max(MinHeight, area.Height));
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(OnWindowMessage);
        }
    }
    private IntPtr OnWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WindowChromeInterop.WmGetMinMaxInfo:
                ApplyWorkAreaMaximize(hwnd, lParam);
                handled = true;
                return IntPtr.Zero;
            case WindowChromeInterop.WmNcHitTest:
                if (IsOverMaximizeButton(lParam))
                {
                    handled = true;
                    return (IntPtr)WindowChromeInterop.HtMaxButton;
                }
                break;
            case WindowChromeInterop.WmNcLButtonDblClk:
                if (wParam.ToInt64() == WindowChromeInterop.HtCaption)
                {
                    ToggleMaximizeRestore();
                    handled = true;
                    return IntPtr.Zero;
                }
                break;
        }

        if (msg == WmDeviceChange && _services.Scanner is ICachedHardwareScanner cachedScanner)
        {
            cachedScanner.Invalidate();
        }

        if (msg == WmSettingChange)
        {
            ThemeManager.RefreshSystemTheme();
        }

        return IntPtr.Zero;
    }

    // UI-12: limita a maximização à área útil do monitor atual (exclui a taskbar em
    // qualquer monitor, inclusive secundário com coordenadas negativas/offset).
    private void ApplyWorkAreaMaximize(IntPtr hwnd, IntPtr lParam)
    {
        IntPtr monitor = WindowChromeInterop.MonitorFromWindow(hwnd, WindowChromeInterop.MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return;
        }

        var info = new WindowChromeInterop.NativeMonitorInfo
        {
            Size = Marshal.SizeOf<WindowChromeInterop.NativeMonitorInfo>()
        };
        if (!WindowChromeInterop.GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        WindowChromeInterop.NativeMinMaxInfo mmi = Marshal.PtrToStructure<WindowChromeInterop.NativeMinMaxInfo>(lParam);
        MaximizePlacement placement = WindowChromeInterop.ComputeMaximizePlacement(info.Monitor, info.Work);
        mmi.MaxPosition.X = placement.X;
        mmi.MaxPosition.Y = placement.Y;
        mmi.MaxSize.X = placement.Width;
        mmi.MaxSize.Y = placement.Height;

        // Preserva os mínimos do WPF mesmo interceptando WM_GETMINMAXINFO.
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        if (MinWidth > 0)
        {
            mmi.MinTrackSize.X = Math.Max(mmi.MinTrackSize.X, (int)Math.Ceiling(MinWidth * dpi.DpiScaleX));
        }

        if (MinHeight > 0)
        {
            mmi.MinTrackSize.Y = Math.Max(mmi.MinTrackSize.Y, (int)Math.Ceiling(MinHeight * dpi.DpiScaleY));
        }

        Marshal.StructureToPtr(mmi, lParam, false);
    }

    private bool IsOverMaximizeButton(IntPtr lParam)
    {
        if (!IsLoaded || !MaximizeRestoreButton.IsVisible ||
            MaximizeRestoreButton.ActualWidth <= 0 || MaximizeRestoreButton.ActualHeight <= 0)
        {
            return false;
        }

        Point topLeft = MaximizeRestoreButton.PointToScreen(new Point(0, 0));
        Point bottomRight = MaximizeRestoreButton.PointToScreen(
            new Point(MaximizeRestoreButton.ActualWidth, MaximizeRestoreButton.ActualHeight));
        ScreenRect rect = ScreenRect.FromPoints(topLeft, bottomRight);
        return rect.Contains(WindowChromeInterop.LParamX(lParam), WindowChromeInterop.LParamY(lParam));
    }
    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsAdministrator):
                PrivilegeVisuals.Apply(PrivilegeBadgeBorder, PrivilegeBadgeText, _vm.IsAdministrator);
                break;
            case nameof(MainViewModel.IsScanning):
                if (_vm.IsScanning) { ScanLoader.Start(); } else { ScanLoader.Stop(); }
                break;
            case nameof(MainViewModel.VisibleInventoryRows):
                if (InventoryListBox.SelectedItem is null && _vm.VisibleInventoryRows.Count > 0)
                {
                    InventoryListBox.SelectedIndex = 0;
                }
                break;
            case nameof(MainViewModel.IsToastVisible):
                _toastTimer.Stop();
                if (_vm.IsToastVisible)
                {
                    _toastTimer.Start();
                }
                break;
            case nameof(MainViewModel.IsUpdatePlanVisible):
                if (_vm.IsUpdatePlanVisible)
                {
                    BtnCancelUpdatePlan.Focus();
                }
                break;
        }
    }
    private void OnStatusAnnouncementRequested(object? sender, StatusAnnouncement announcement)
    {
        if (Dispatcher.CheckAccess())
        {
            StatusAnnouncer.Announce(announcement);
        }
        else
        {
            Dispatcher.Invoke(() => StatusAnnouncer.Announce(announcement));
        }
    }

    private async Task ExecuteScanAsync(bool forceRefresh = false)
    {
        if (_vm.IsScanning)
        {
            return;
        }
        string policy = PolicyCombo.SelectedItem is ComboBoxItem { Tag: string tag } ? tag : "StabilityFirst";
        await _vm.RunScanAsync(policy, forceRefresh);
    }
    private void OnScanNowClick(object sender, RoutedEventArgs e) => _ = ExecuteScanAsync();
    private void OnForceRefreshClick(object sender, RoutedEventArgs e) => _ = ExecuteScanAsync(forceRefresh: true);
    private void OnScanFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!_isInitializingControls)
        {
            _vm.SetScanFilterFromFlags(
                FilterDrivers.IsChecked == true,
                FilterGames.IsChecked == true,
                FilterEssential.IsChecked == true,
                FilterOptional.IsChecked == true);
        }
    }
    private void OnInventoryFilterChanged(object sender, RoutedEventArgs e) =>
        _vm.SetInventoryFilter(InventorySearchBox.Text, InventoryFaultyCheck.IsChecked == true);
    private void OnRefreshInventoryClick(object sender, RoutedEventArgs e) =>
        _ = _vm.RefreshInventoryAsync();
    private void OnInventorySelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _vm.SelectInventory(InventoryListBox.SelectedItem as InventoryRow);
    private async void OnApplySingleClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ScanCandidateRow row })
        {
            await _vm.ApplyCandidateAsync(row);
        }
    }
    private void OnUpdateAllClick(object sender, RoutedEventArgs e) => _vm.OpenUpdateAllPlan();
    private void OnCancelUpdatePlanClick(object sender, RoutedEventArgs e) => _vm.CancelUpdatePlan();
    private async void OnConfirmUpdatePlanClick(object sender, RoutedEventArgs e) => await _vm.ConfirmUpdateAllAsync();
    private void OnCancelUpdateClick(object sender, RoutedEventArgs e) => _vm.CancelUpdate();
    private async void OnExportSelectedBackupClick(object sender, RoutedEventArgs e)
    {
        if (InventoryListBox.SelectedItem is InventoryRow row)
        {
            await _vm.BackupDeviceAsync(row);
        }
    }
    private async void OnBackupAllClick(object sender, RoutedEventArgs e) => await _vm.BackupAllAsync();
    private async void OnCreateRestorePointClick(object sender, RoutedEventArgs e) => await _vm.CreateRestorePointAsync();
    private async void OnRollbackClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: long historyId })
        {
            await _vm.RollbackAsync(historyId);
        }
    }
    private async void OnExportPrivacyClick(object sender, RoutedEventArgs e) => await _vm.ExportPrivacyDataAsync();
    private async void OnCleanupRetentionClick(object sender, RoutedEventArgs e)
    {
        AppSettings settings = _vm.Settings;
        await _vm.CleanupRetentionAsync(
            ParsePositiveInt(RetentionCacheDaysBox.Text, settings.CacheRetentionDays),
            ParsePositiveInt(RetentionDownloadDaysBox.Text, settings.TemporaryDownloadRetentionDays),
            ParsePositiveInt(RetentionMaxBackupsBox.Text, settings.MaxBackups));
    }
    private async void OnExportInventoryCsvClick(object sender, RoutedEventArgs e) =>
        await _vm.ExportInventoryDataAsync(ExportFormat.Csv);
    private async void OnExportInventoryJsonClick(object sender, RoutedEventArgs e) =>
        await _vm.ExportInventoryDataAsync(ExportFormat.Json);
    private async void OnExportHistoryCsvClick(object sender, RoutedEventArgs e) =>
        await _vm.ExportHistoryDataAsync(ExportFormat.Csv);
    private async void OnExportHistoryJsonClick(object sender, RoutedEventArgs e) =>
        await _vm.ExportHistoryDataAsync(ExportFormat.Json);
    private async void OnErasePrivacyClick(object sender, RoutedEventArgs e) =>
        await _vm.ErasePrivacyDataAsync(SwitchEraseBackups.IsChecked == true);
    private async void OnAddIgnoreClick(object sender, RoutedEventArgs e)
    {
        string? reason = string.IsNullOrWhiteSpace(IgnoreReasonBox.Text) ? null : IgnoreReasonBox.Text;
        if (await _vm.AddIgnoredAsync(IgnoreKeyBox.Text, reason))
        {
            IgnoreKeyBox.Text = string.Empty;
            IgnoreReasonBox.Text = string.Empty;
        }
    }
    private async void OnRemoveIgnoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key })
        {
            await _vm.RemoveIgnoredAsync(key);
        }
    }
    private async void OnUndoIgnoreClick(object sender, RoutedEventArgs e) => await _vm.UndoLastIgnoreAsync();
    private void OnScanRowOverflowClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.IsOpen = true;
        }
    }
    private async void OnIgnoreScanRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: ScanCandidateRow row })
        {
            await _vm.IgnoreScanRowAsync(row);
        }
    }
    private async void OnUndoToastClick(object sender, RoutedEventArgs e) => await _vm.UndoLastIgnoreAsync();
    private void OnRestartAsAdminClick(object sender, RoutedEventArgs e)
    {
        if (!AdminRelauncher.TryRestartElevated(out Exception? error) && error is not null)
        {
            AppLog.Error("ui.elevation", Strings.Get("LogElevationRestartFailed"), error);
            StatusFooterText.Text = UserErrorMapper.ToUserMessage(error, Strings.Get("OpRestartAsAdmin"));
        }
    }
    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) => ToggleMaximizeRestore();
    private void ToggleMaximizeRestore() =>
        WindowState = WindowChromeInterop.ToggleMaximizeState(WindowState);
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}