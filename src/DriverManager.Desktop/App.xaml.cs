using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Elevation;
using DriverManager.Core.Observability;
using DriverManager.Core.Settings;
using DriverManager.Desktop.Elevation;
using DriverManager.Desktop.Infrastructure;
using DriverManager.Desktop.Themes;

namespace DriverManager.Desktop;

public partial class App : Application
{
    private FileAppLogger? _logger;
    private SingleInstance? _singleInstance;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new FileAppLogger();
        AppLog.Current = _logger;

        if (ElevationArguments.TryParse(e.Args, out string requestPath, out string resultPath))
        {
            // O host elevado é um segundo processo por design: não aplica instância única.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            await ElevationHost.RunAsync(requestPath, resultPath);
            Shutdown();
            return;
        }

        _singleInstance = new SingleInstance();
        if (!_singleInstance.TryAcquire())
        {
            SingleInstance.FocusExistingInstance();
            Shutdown();
            return;
        }

        RegisterGlobalExceptionHandlers();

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

        var splash = new SplashWindow();
        splash.Show();

        try
        {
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
        finally
        {
            splash.Close();
        }
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception exception)
            {
                GlobalExceptionHandler.Handle(exception, AppLog.Current, "app.crash");
            }
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            GlobalExceptionHandler.Handle(args.Exception, AppLog.Current, "app.task");
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        string message = GlobalExceptionHandler.Handle(e.Exception, AppLog.Current, "app.ui");
        MessageBox.Show(message, "Driver Manager", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info("desktop.exit", "Aplicação desktop encerrada.", new Dictionary<string, object?> { ["exitCode"] = e.ApplicationExitCode });
        _singleInstance?.Dispose();
        _logger?.Dispose();
        base.OnExit(e);
    }
}
