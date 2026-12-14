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

        string? errorMessage = null;
        await SafeExecute.RunAsync(
            () => RunStartupAsync(e),
            _logger,
            "app.startup",
            message => errorMessage = message);

        if (errorMessage is not null)
        {
            MessageDialog.ShowError(MainWindow, errorMessage);
            Shutdown();
        }
    }

    private async Task RunStartupAsync(StartupEventArgs e)
    {
        var startupClock = Stopwatch.StartNew();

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

        if (e.Args.Any(static a => a.Equals("--scheduled-scan", StringComparison.OrdinalIgnoreCase)))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exitCode = await ScheduledScanHost.RunAsync();
            Shutdown(exitCode);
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

        // O splash agora é um overlay da própria MainWindow: evita criar uma segunda janela WPF
        // no cold start e deixa o primeiro frame interativo disponível antes do scan.
        MainWindow mainWindow = _services.GetRequiredService<MainWindow>();
        if (startMinimized)
        {
            mainWindow.WindowState = WindowState.Minimized;
        }

        MainWindow = mainWindow;
        mainWindow.Show();
        int windowShownMs = (int)startupClock.Elapsed.TotalMilliseconds;

        if (startMinimized)
        {
            _tray = new TrayController(mainWindow);
            _tray?.HideToTray();
        }
        else
        {
            // Tray (WinForms/NotifyIcon + extração de ícone) fica fora do caminho crítico do primeiro frame.
            _ = Dispatcher.BeginInvoke(
                DispatcherPriority.ApplicationIdle,
                new Action(() => _tray ??= new TrayController(mainWindow)));
        }

        // Mede o tempo até a janela principal estar pronta para interação (frame + dispatcher livre).
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        startupClock.Stop();
        TimeSpan interactiveFor = startupClock.Elapsed;
        AppLog.Info(
            "desktop.ready",
            "Janela principal interativa.",
            new Dictionary<string, object?>
            {
                ["interactiveMs"] = (int)interactiveFor.TotalMilliseconds,
                ["windowShownMs"] = windowShownMs,
                ["withinBudget"] = StartupBudget.IsWithinInteractiveBudget(TimeSpan.FromMilliseconds(windowShownMs))
            });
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
        MessageDialog.ShowError(MainWindow, message);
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
