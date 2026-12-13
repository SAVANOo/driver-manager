using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using DriverManager.Core.Backup;
using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.Themes;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Desktop;

public partial class MainWindow : Window
{
    private readonly JsonSettingsStore _settingsStore;
    private readonly IStartupManager _startupManager;
    private readonly SqliteStateRepository _repository;
    private readonly IHardwareScanner _scanner;
    private readonly DriverScanCoordinator _scanCoordinator;
    private readonly IPrivilegeChecker _privilegeChecker;
    private readonly IRestorePointService _restorePointService;
    private readonly IBackupService _backupService;
    private readonly DriverUpdateOrchestrator _orchestrator;
    private readonly HttpClient _httpClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    private AppSettings _settings;
    private bool _isInitializingControls = true;
    private bool _isScanning;
    private List<ScanCandidateRow> _allScanRows = [];
    private List<InventoryRow> _allInventoryRows = [];
    private Storyboard? _scanStoryboard;

    public MainWindow(JsonSettingsStore settingsStore, AppSettings initialSettings)
    {
        _settingsStore = settingsStore;
        _settings = initialSettings;
        _startupManager = new WindowsRegistryStartupManager();
        _repository = new SqliteStateRepository();
        _scanner = new WmiHardwareScanner();
        _scanCoordinator = new DriverScanCoordinator(_scanner, _repository, new VersionRankingEngine());
        _privilegeChecker = new WindowsPrivilegeChecker();

        var processRunner = new SystemProcessRunner();
        var signatureValidator = new AuthenticodeSignatureValidator();
        _restorePointService = new WmiRestorePointService();
        _backupService = new PnpUtilBackupService(processRunner, _repository, _restorePointService);
        var downloader = new ResumableHttpDownloader(_httpClient, signatureValidator);
        var extractor = new WindowsPackageExtractor(processRunner);
        var installer = new PnpUtilDriverInstaller(processRunner);
        var wuaInstaller = new ComWuaInstaller();

        _orchestrator = new DriverUpdateOrchestrator(
            _privilegeChecker,
            _backupService,
            _restorePointService,
            downloader,
            extractor,
            signatureValidator,
            installer,
            _repository,
            wuaInstaller);

        InitializeComponent();
        InitializeUiState();

        Loaded += OnWindowLoaded;
        Closed += (_, _) => _httpClient.Dispose();
    }

    private void InitializeUiState()
    {
        bool isAdmin = _privilegeChecker.IsAdministrator();
        PrivilegeBadgeText.Text = isAdmin ? "Administrador" : "Modo Leitura (Sem Admin)";
        PrivilegeBadgeBorder.SetResourceReference(
            Border.BackgroundProperty,
            isAdmin ? "OkSoftBrush" : "WarnSoftBrush");
        PrivilegeBadgeText.SetResourceReference(
            TextBlock.ForegroundProperty,
            isAdmin ? "OkBrush" : "WarnBrush");

        NonAdminBanner.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;

        PolicyCombo.SelectedIndex = _settings.RankingPolicy == "LatestFirst" ? 1 : 0;
        ThemeCombo.SelectedIndex = string.Equals(_settings.Theme, "light", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        SwitchStartWithWindows.IsChecked = _startupManager.IsEnabled() || _settings.StartWithWindows;
        SwitchAutoScan.IsChecked = _settings.AutoScanOnStartup;
        SwitchAutoBackup.IsChecked = _settings.AutoBackupBeforeUpdate;
        SwitchIncludeOptional.IsChecked = _settings.IncludeOptionalInUpdateAll;

        _isInitializingControls = false;
        UpdateScanEmptyState(filteredCount: 0);
        UpdateActionTooltips(updateAllCount: 0);
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        await LoadHistoryAsync();
        if (_settings.AutoScanOnStartup)
        {
            await RunScanAsync();
        }
        else
        {
            await LoadInventoryOnlyAsync();
        }
    }

    private async Task LoadInventoryOnlyAsync()
    {
        try
        {
            StatusFooterText.Text = "Carregando inventário PnP...";
            IReadOnlyList<DeviceInventoryItem> inventory = await _scanner.ScanAsync();
            BindInventory(inventory);
            StatusFooterText.Text = $"Inventário carregado ({inventory.Count} dispositivos).";
        }
        catch (Exception ex)
        {
            StatusFooterText.Text = $"Erro ao carregar inventário: {ex.Message}";
        }
    }

    private async Task RunScanAsync()
    {
        _isScanning = true;
        BtnScanNow.IsEnabled = false;
        BtnUpdateAll.IsEnabled = false;
        StartRadarAnimation();
        UpdateScanEmptyState(filteredCount: _allScanRows.Count);
        UpdateActionTooltips(updateAllCount: 0);

        try
        {
            RankingPolicy policy = PolicyCombo.SelectedIndex == 1
                ? RankingPolicy.LatestFirst
                : RankingPolicy.StabilityFirst;

            var progress = new Progress<ScanProgress>(p =>
            {
                ScanStageText.Text = p.Stage;
                ScanProgressBar.Value = p.Percentage;
                ScanDevicesProgressText.Text = p.TotalDevices > 0
                    ? $"{p.Percentage}% · {p.TotalDevices} dispositivos"
                    : $"{p.Percentage}%";
            });

            IDriverCatalogProvider[] providers =
            [
                new WuaCatalogProvider(online: false),
                new WingetGameRuntimeProvider()
            ];

            ScanCoordinatorResult result = await _scanCoordinator.ScanAsync(
                providers,
                policy,
                progress,
                partial => Dispatcher.Invoke(() => ApplyCoordinatorSnapshot(partial)),
                CancellationToken.None);

            ApplyCoordinatorSnapshot(result);

            int essentialCount = _allScanRows.Count(static r => !r.IsOptional);
            int optionalCount = _allScanRows.Count(static r => r.IsOptional);
            ScanSubtitleText.Text = $"Última verificação: {DateTime.Now:HH:mm:ss} · {essentialCount} essencial(is), {optionalCount} opcional(is)";
            StatusFooterText.Text = $"Verificação concluída: {_allScanRows.Count} item(ns) pendente(s).";
        }
        catch (Exception ex)
        {
            StatusFooterText.Text = $"Falha no scanner: {ex.Message}";
        }
        finally
        {
            _isScanning = false;
            StopRadarAnimation();
            BtnScanNow.IsEnabled = true;
            ApplyScanFilters();
        }
    }

    private void ApplyCoordinatorSnapshot(ScanCoordinatorResult snapshot)
    {
        if (snapshot.Inventory.Count > 0 && _allInventoryRows.Count != snapshot.Inventory.Count)
        {
            BindInventory(snapshot.Inventory);
        }

        _allScanRows = snapshot.Candidates
            .GroupBy(static c => c.InventoryItem?.Device.DeviceId ?? c.Package.PackageId, StringComparer.OrdinalIgnoreCase)
            .Select(static g => ScanCandidateRow.FromCandidate(g.First()))
            .ToList();

        NavScannerCount.Text = _allScanRows.Count.ToString(CultureInfo.CurrentCulture);
        ApplyScanFilters();
    }

    private void BindInventory(IReadOnlyList<DeviceInventoryItem> inventory)
    {
        _allInventoryRows = inventory.Select(InventoryRow.FromItem).ToList();
        NavInventoryCount.Text = _allInventoryRows.Count.ToString(CultureInfo.CurrentCulture);

        int faulty = _allInventoryRows.Count(static r => !r.IsHealthy);
        InventorySubtitleText.Text = $"{_allInventoryRows.Count} dispositivos PnP · {faulty} com pendência/erro";
        ApplyInventoryFilters();
    }

    private void ApplyScanFilters()
    {
        if (ScanItemsControl is null)
        {
            return;
        }

        IEnumerable<ScanCandidateRow> query = _allScanRows;
        if (FilterDrivers.IsChecked == true)
        {
            query = query.Where(static r => !r.IsGameRuntime);
        }
        else if (FilterGames.IsChecked == true)
        {
            query = query.Where(static r => r.IsGameRuntime);
        }
        else if (FilterEssential.IsChecked == true)
        {
            query = query.Where(static r => !r.IsOptional);
        }
        else if (FilterOptional.IsChecked == true)
        {
            query = query.Where(static r => r.IsOptional);
        }

        List<ScanCandidateRow> filtered = query.ToList();
        ScanItemsControl.ItemsSource = filtered;

        int updateAllCount = _settings.IncludeOptionalInUpdateAll
            ? _allScanRows.Count
            : _allScanRows.Count(static r => !r.IsOptional);

        BtnUpdateAll.Content = $"Atualizar Todos ({updateAllCount})";
        BtnUpdateAll.IsEnabled = !_isScanning && updateAllCount > 0;

        UpdateScanEmptyState(filtered.Count);
        UpdateActionTooltips(updateAllCount);
    }

    private void UpdateScanEmptyState(int filteredCount)
    {
        if (ScanEmptyStateBorder is null)
        {
            return;
        }

        if (filteredCount > 0)
        {
            ScanEmptyStateBorder.Visibility = Visibility.Collapsed;
            return;
        }

        ScanEmptyStateBorder.Visibility = Visibility.Visible;
        if (_isScanning)
        {
            ScanEmptyTitle.Text = "Verificando dispositivos e fontes...";
            ScanEmptyDescription.Text = "Assim que o Windows Update e o Winget responderem, os itens disponíveis aparecerão aqui automaticamente.";
        }
        else if (_allScanRows.Count == 0)
        {
            ScanEmptyTitle.Text = "Tudo atualizado por aqui";
            ScanEmptyDescription.Text = "Nenhuma atualização de driver ou componente de jogo pendente foi encontrada nesta verificação.";
        }
        else
        {
            ScanEmptyTitle.Text = "Nenhum item neste filtro";
            ScanEmptyDescription.Text = "Há pendências em outras categorias. Selecione 'Todos' para visualizar tudo o que foi encontrado.";
        }
    }

    private void UpdateActionTooltips(int updateAllCount)
    {
        if (BtnUpdateAll is null)
        {
            return;
        }

        if (_isScanning)
        {
            BtnUpdateAll.ToolTip = "Aguarde a conclusão da verificação atual antes de atualizar em lote.";
        }
        else if (updateAllCount == 0)
        {
            BtnUpdateAll.ToolTip = _allScanRows.Count > 0
                ? "Há apenas itens opcionais pendentes. Ative 'Incluir componentes opcionais' em Configurações ou atualize individualmente."
                : "Nenhuma atualização pendente disponível para instalar.";
        }
        else if (!_privilegeChecker.IsAdministrator())
        {
            BtnUpdateAll.ToolTip = $"Há {updateAllCount} item(ns) pronto(s), mas a instalação exige privilégios de Administrador.";
        }
        else
        {
            BtnUpdateAll.ToolTip = $"Cria backup + ponto de restauração e instala {updateAllCount} item(ns) pendente(s).";
        }
    }

    private void ApplyInventoryFilters()
    {
        if (InventoryListBox is null)
        {
            return;
        }

        string search = InventorySearchBox.Text?.Trim() ?? string.Empty;
        bool faultyOnly = InventoryFaultyCheck.IsChecked == true;

        IEnumerable<InventoryRow> query = _allInventoryRows;
        if (faultyOnly)
        {
            query = query.Where(static r => !r.IsHealthy);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(r =>
                r.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.DeviceClass.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.Item.Device.DeviceId.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.Item.Device.HardwareIds.Any(id => id.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        List<InventoryRow> filtered = query.ToList();
        InventoryListBox.ItemsSource = filtered;
        if (filtered.Count > 0 && InventoryListBox.SelectedItem is null)
        {
            InventoryListBox.SelectedIndex = 0;
        }
    }

    private async Task LoadHistoryAsync()
    {
        IReadOnlyList<UpdateHistoryEntry> entries = await _repository.GetHistoryAsync(50);
        HistoryItemsControl.ItemsSource = entries.Select(HistoryRow.FromEntry).ToList();
    }

    private void StartRadarAnimation()
    {
        ScanProgressPanel.Visibility = Visibility.Visible;
        ScanProgressBar.Value = 8;

        var spinAnim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.0))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(spinAnim, RadarRotate);
        Storyboard.SetTargetProperty(spinAnim, new PropertyPath(System.Windows.Media.RotateTransform.AngleProperty));

        var pulseAnim = new DoubleAnimation(1.0, 0.55, TimeSpan.FromSeconds(0.65))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(pulseAnim, ScanProgressBar);
        Storyboard.SetTargetProperty(pulseAnim, new PropertyPath(OpacityProperty));

        _scanStoryboard = new Storyboard();
        _scanStoryboard.Children.Add(spinAnim);
        _scanStoryboard.Children.Add(pulseAnim);
        _scanStoryboard.Begin();
    }

    private void StopRadarAnimation()
    {
        _scanStoryboard?.Stop();
        ScanProgressBar.Opacity = 1.0;
        ScanProgressPanel.Visibility = Visibility.Collapsed;
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (ViewScanner is null)
        {
            return;
        }

        ViewScanner.Visibility = NavScanner.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewInventory.Visibility = NavInventory.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewBackup.Visibility = NavBackup.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ViewSettings.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRestartAsAdminClick(object sender, RoutedEventArgs e)
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            StatusFooterText.Text = $"Elevação cancelada ou falhou: {ex.Message}";
        }
    }

    private async void OnScanNowClick(object sender, RoutedEventArgs e) => await RunScanAsync();

    private void OnScanFilterChanged(object sender, RoutedEventArgs e) => ApplyScanFilters();

    private void OnInventoryFilterChanged(object sender, RoutedEventArgs e) => ApplyInventoryFilters();

    private void OnInventorySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (InventoryListBox.SelectedItem is not InventoryRow row)
        {
            return;
        }

        Device dev = row.Item.Device;
        InstalledDriver? drv = row.Item.InstalledDriver;

        DetailDeviceName.Text = dev.Name;
        DetailManufacturer.Text = $"Fabricante: {dev.Manufacturer ?? "-"}";
        DetailVersion.Text = $"Versão: {drv?.DriverVersion ?? "-"}";
        DetailDate.Text = $"Data: {drv?.DriverDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "-"}";
        DetailInf.Text = $"INF: {drv?.InfName ?? "-"}";
        DetailHardwareIdsBox.Text = dev.HardwareIds.Count > 0
            ? string.Join(Environment.NewLine, dev.HardwareIds)
            : "(Nenhum Hardware ID registrado)";
    }

    private async void OnApplySingleClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ScanCandidateRow row })
        {
            return;
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Para instalar ou atualizar drivers é necessário executar o Driver Manager como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        StatusFooterText.Text = $"Aplicando '{row.Title}'...";
        OrchestrationResult result = await _orchestrator.ApplyCandidateAsync(
            row.Candidate,
            dryRun: false,
            createRestorePoint: _settings.CreateRestorePoint);

        StatusFooterText.Text = result.Message;
        await LoadHistoryAsync();
        if (result.Succeeded)
        {
            await RunScanAsync();
        }
    }

    private async void OnUpdateAllClick(object sender, RoutedEventArgs e)
    {
        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Para atualizar drivers em lote é necessário executar o Driver Manager como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        List<ScanCandidateRow> targets = _settings.IncludeOptionalInUpdateAll
            ? _allScanRows
            : _allScanRows.Where(static r => !r.IsOptional).ToList();

        if (targets.Count == 0)
        {
            return;
        }

        BtnUpdateAll.IsEnabled = false;
        bool createRp = _settings.CreateRestorePoint;

        foreach (ScanCandidateRow row in targets)
        {
            StatusFooterText.Text = $"Atualizando '{row.Title}'...";
            OrchestrationResult res = await _orchestrator.ApplyCandidateAsync(
                row.Candidate,
                dryRun: false,
                createRestorePoint: createRp);
            createRp = false;
            StatusFooterText.Text = res.Message;
        }

        await LoadHistoryAsync();
        await RunScanAsync();
    }

    private async void OnExportSelectedBackupClick(object sender, RoutedEventArgs e)
    {
        if (InventoryListBox.SelectedItem is not InventoryRow row)
        {
            return;
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Exportar drivers via pnputil exige execução como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        BackupExecutionResult res = await _backupService.BackupDeviceAsync(
            row.Item,
            outputDirectory: null,
            createRestorePoint: _settings.CreateRestorePoint);
        StatusFooterText.Text = res.Message;
    }

    private async void OnBackupAllClick(object sender, RoutedEventArgs e)
    {
        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Exportar todos os drivers exige execução como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        StatusFooterText.Text = "Exportando todos os drivers instalados...";
        BackupExecutionResult res = await _backupService.BackupAllAsync(null, _settings.CreateRestorePoint);
        StatusFooterText.Text = res.Message;
    }

    private async void OnCreateRestorePointClick(object sender, RoutedEventArgs e)
    {
        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Criar Ponto de Restauração exige execução como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        RestorePointResult res = await _restorePointService.CreateRestorePointAsync("DriverManager Manual Restore Point");
        StatusFooterText.Text = res.Message;
    }

    private async void OnRollbackClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: long historyId })
        {
            return;
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            MessageBox.Show(
                "Executar rollback exige execução como Administrador.",
                "Elevação Necessária",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        OrchestrationResult res = await _orchestrator.RollbackAsync(historyId, dryRun: false);
        StatusFooterText.Text = res.Message;
        await LoadHistoryAsync();
    }

    private async void OnThemeComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingControls || ThemeCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        string theme = item.Tag?.ToString() ?? "dark";
        ThemeManager.ApplyTheme(theme);
        _settings = _settings with { Theme = theme };
        await _settingsStore.SaveAsync(_settings);
        StatusFooterText.Text = theme == "light"
            ? "Tema alterado para Claro (Crimson Light)."
            : "Tema alterado para Escuro (Obsidian Crimson).";
    }

    private async void OnSettingsToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializingControls)
        {
            return;
        }

        bool startWithWin = SwitchStartWithWindows.IsChecked == true;
        _startupManager.SetEnabled(startWithWin);

        _settings = _settings with
        {
            StartWithWindows = startWithWin,
            AutoScanOnStartup = SwitchAutoScan.IsChecked == true,
            AutoBackupBeforeUpdate = SwitchAutoBackup.IsChecked == true,
            CreateRestorePoint = SwitchAutoBackup.IsChecked == true,
            IncludeOptionalInUpdateAll = SwitchIncludeOptional.IsChecked == true
        };

        await _settingsStore.SaveAsync(_settings);
        ApplyScanFilters();
        StatusFooterText.Text = "Configurações salvas.";
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
