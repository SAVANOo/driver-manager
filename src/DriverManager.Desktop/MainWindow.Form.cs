using System.Windows;
using System.Windows.Controls;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Desktop;

/// <summary>
/// Bindings de formulário (configurações, tema e navegação lateral) separados do
/// fluxo de ações. Mantém o code-behind principal enxuto (UI-01).
/// </summary>
public partial class MainWindow
{
    private void InitializeControlsFromSettings()
    {
        AppSettings settings = _vm.Settings;
        PolicyCombo.SelectedIndex = settings.RankingPolicy == "LatestFirst" ? 1 : 0;
        ThemeCombo.SelectedIndex = DriverManager.Desktop.Themes.ThemeManager.NormalizePreference(settings.Theme) switch
        {
            DriverManager.Desktop.Themes.ThemeManager.LightPreference => 1,
            DriverManager.Desktop.Themes.ThemeManager.SystemPreference => 2,
            _ => 0
        };
        SwitchStartWithWindows.IsChecked = new WindowsRegistryStartupManager().IsEnabled() || settings.StartWithWindows;
        SwitchAutoScan.IsChecked = settings.AutoScanOnStartup;
        SwitchAutoBackup.IsChecked = settings.AutoBackupBeforeUpdate;
        SwitchIncludeOptional.IsChecked = settings.IncludeOptionalInUpdateAll;
        SwitchOnlineWua.IsChecked = settings.OnlineWua;
        SwitchIncludeCatalog.IsChecked = settings.IncludeCatalog;
        _isInitializingControls = false;
    }
    private async void OnThemeComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializingControls && ThemeCombo.SelectedItem is ComboBoxItem item)
        {
            await _vm.ChangeThemeAsync(item.Tag?.ToString() ?? "dark");
        }
    }
    private async void OnSettingsToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializingControls)
        {
            return;
        }
        await _vm.SaveSettingsFromUiAsync(
            startWithWindows: SwitchStartWithWindows.IsChecked == true,
            autoScan: SwitchAutoScan.IsChecked == true,
            autoBackup: SwitchAutoBackup.IsChecked == true,
            includeOptional: SwitchIncludeOptional.IsChecked == true,
            onlineWua: SwitchOnlineWua.IsChecked == true,
            includeCatalog: SwitchIncludeCatalog.IsChecked == true);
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
}
