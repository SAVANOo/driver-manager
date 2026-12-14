using System.Diagnostics;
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
using Microsoft.Extensions.DependencyInjection;

namespace DriverManager.Desktop;

public partial class App : Application
{
    private FileAppLogger? _logger;
    private FileOperationAuditLogger? _audit;
    private SingleInstance? _singleInstance;
    private ServiceProvider? _services;
    private TrayController? _tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new FileAppLogger();
        AppLog.Current = _logger;
        _audit = new FileOperationAuditLogger();
        OperationAudit.Current = _audit;
        OperationAudit.BeginCorrelation();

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

        // Tema aplicado antes do splash para evitar troca de paleta visível (flicker).
        var settingsStore = new JsonSettingsStore();
        AppSettings settings = await settingsStore.LoadAsync();
        ThemeManager.ApplyTheme(settings.Theme);
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;

        _services = DesktopComposition
            .CreateServices(settingsStore, settings, action => Dispatcher.Invoke(action))
            .BuildServiceProvider();

        var splash = new SplashWindow();
        splash.Show();
        // Garante o primeiro frame renderizado do splash antes de montar a janela principal.
        await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Render);
        var splashClock = Stopwatch.StartNew();
        TimeSpan prepareDuration = TimeSpan.Zero;
        MainWindow? mainWindow = null;

        try
        {
            mainWindow = _services.GetRequiredService<MainWindow>();
            _tray = new TrayController(mainWindow);
            if (startMinimized)
            {
                mainWindow.WindowState = WindowState.Minimized;
            }

            // Registra a janela principal antes de fechar o splash para não encerrar o app.
            MainWindow = mainWindow;
            prepareDuration = splashClock.Elapsed;
            TimeSpan closeDelay = SplashSchedule.CloseDelayAfter(prepareDuration);
            if (closeDelay > TimeSpan.Zero)
            {
                await Task.Delay(closeDelay);
            }
        }
        finally
        {
            splashClock.Stop();
            TimeSpan visibleFor = splashClock.Elapsed;
            AppLog.Info(
                "desktop.splash",
                "Splash exibido.",
                new Dictionary<string, object?>
                {
                    ["visibleMs"] = (int)visibleFor.TotalMilliseconds,
                    ["prepareMs"] = (int)prepareDuration.TotalMilliseconds,
                    ["withinBudget"] = SplashSchedule.IsWithinBudget(visibleFor)
                });
            // Fecha antes de renderizar a janela principal para manter o splash dentro do orçamento de 800ms.
            splash.Close();
        }

        mainWindow?.Show();
        if (startMinimized)
        {
            _tray?.HideToTray();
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

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            ThemeManager.RefreshSystemTheme();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        AppLog.Info("desktop.exit", "Aplicação desktop encerrada.", new Dictionary<string, object?> { ["exitCode"] = e.ApplicationExitCode });
        _singleInstance?.Dispose();
        _tray?.Dispose();
        _services?.Dispose();
        _audit?.Dispose();
        _logger?.Dispose();
        base.OnExit(e);
    }
}
