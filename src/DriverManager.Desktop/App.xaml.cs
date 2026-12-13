using DriverManager.Core.Elevation;
using System.Reflection;
using System.Windows;
using DriverManager.Core.Observability;
using DriverManager.Core.Settings;
using DriverManager.Desktop.Elevation;
using DriverManager.Desktop.Themes;

namespace DriverManager.Desktop;

public partial class App : Application
{
    private FileAppLogger? _logger;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new FileAppLogger();
        AppLog.Current = _logger;

        if (ElevationArguments.TryParse(e.Args, out string requestPath, out string resultPath))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await ElevationHost.RunAsync(requestPath, resultPath);
            Shutdown();
            return;
        }

        bool startMinimized = e.Args.Any(static a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        AppLog.Info(
            "desktop.start",
            "Aplicação desktop iniciada.",
            new Dictionary<string, object?>
            {
                ["version"] = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown",
                ["startMinimized"] = startMinimized
            });

        var settingsStore = new JsonSettingsStore();
        AppSettings settings = await settingsStore.LoadAsync();
        ThemeManager.ApplyTheme(settings.Theme);

        var mainWindow = new MainWindow(settingsStore, settings);
        if (startMinimized)
        {
            mainWindow.WindowState = WindowState.Minimized;
        }

        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info("desktop.exit", "Aplicação desktop encerrada.", new Dictionary<string, object?> { ["exitCode"] = e.ApplicationExitCode });
        _logger?.Dispose();
        base.OnExit(e);
    }
}
