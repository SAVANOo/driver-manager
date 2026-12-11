using System.Windows;
using DriverManager.Core.Settings;
using DriverManager.Desktop.Themes;

namespace DriverManager.Desktop;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsStore = new JsonSettingsStore();
        AppSettings settings = await settingsStore.LoadAsync();
        ThemeManager.ApplyTheme(settings.Theme);

        bool startMinimized = e.Args.Any(static a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        var mainWindow = new MainWindow(settingsStore, settings);
        if (startMinimized)
        {
            mainWindow.WindowState = WindowState.Minimized;
        }

        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
