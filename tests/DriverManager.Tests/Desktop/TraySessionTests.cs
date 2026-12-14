using DriverManager.Desktop.Infrastructure;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Cobre o comportamento de bandeja (PROD-06): fechar oculta, duplo-clique/menu
/// restaura, "Sair" encerra e o autostart inicia oculto via --minimized.
/// </summary>
public sealed class TraySessionTests
{
    [Fact]
    public void Constructor_ShowsTrayIcon()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out _);

        Assert.True(icon.IsVisible);
    }

    [Fact]
    public void HandleWindowClosing_HidesToTrayAndCancelsClose()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out Recorder recorder);

        bool cancel = session.HandleWindowClosing();

        Assert.True(cancel);
        Assert.Equal(1, recorder.HideCount);
        Assert.Equal(0, recorder.RestoreCount);
        Assert.Equal(0, recorder.ExitCount);
        Assert.False(session.IsExitRequested);
        Assert.True(icon.IsVisible);
    }

    [Fact]
    public void RestoreRequested_DoubleClickOrMenuRestoresWindow()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out Recorder recorder);

        icon.RaiseRestoreRequested();

        Assert.Equal(1, recorder.RestoreCount);
        Assert.Equal(0, recorder.ExitCount);
    }

    [Fact]
    public void ExitRequested_HidesIconAndExitsOnce()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out Recorder recorder);

        icon.RaiseExitRequested();
        icon.RaiseExitRequested();

        Assert.True(session.IsExitRequested);
        Assert.False(icon.IsVisible);
        Assert.Equal(1, recorder.ExitCount);
    }

    [Fact]
    public void HandleWindowClosing_AfterExitRequested_AllowsClose()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out _);

        icon.RaiseExitRequested();
        bool cancel = session.HandleWindowClosing();

        Assert.False(cancel);
    }

    [Fact]
    public void RestoreRequested_AfterExitRequested_DoesNothing()
    {
        var icon = new FakeTrayIcon();
        using var session = CreateSession(icon, out Recorder recorder);

        icon.RaiseExitRequested();
        icon.RaiseRestoreRequested();

        Assert.Equal(0, recorder.RestoreCount);
    }

    [Fact]
    public void Dispose_UnsubscribesAndDisposesIcon()
    {
        var icon = new FakeTrayIcon();
        var session = CreateSession(icon, out Recorder recorder);
        session.Dispose();

        icon.RaiseRestoreRequested();
        icon.RaiseExitRequested();

        Assert.True(icon.IsDisposed);
        Assert.Equal(0, recorder.RestoreCount);
        Assert.Equal(0, recorder.ExitCount);
    }

    [Fact]
    public void DesktopIntegration_CloseCancelsToTrayAndAutostartHidesWindow()
    {
        string appXaml = File.ReadAllText(DesktopFile("App.xaml"));
        string app = File.ReadAllText(DesktopFile("App.xaml.cs"));
        string controller = File.ReadAllText(DesktopFile("Infrastructure", "TrayController.cs"));

        Assert.Contains("ShutdownMode=\"OnExplicitShutdown\"", appXaml, StringComparison.Ordinal);
        Assert.Contains("--minimized", app, StringComparison.Ordinal);
        Assert.Contains("new TrayController(mainWindow)", app, StringComparison.Ordinal);
        Assert.Contains("_tray?.HideToTray()", app, StringComparison.Ordinal);
        Assert.Contains("_tray?.Dispose()", app, StringComparison.Ordinal);
        Assert.Contains("e.Cancel = true", controller, StringComparison.Ordinal);
        Assert.Contains("Application.Current?.Shutdown()", controller, StringComparison.Ordinal);
    }

    [Fact]
    public void TrayIconImplementation_UsesNotifyIconWithExitMenu()
    {
        string icon = File.ReadAllText(DesktopFile("Infrastructure", "NotifyIconTrayIcon.cs"));

        Assert.Contains("NotifyIcon", icon, StringComparison.Ordinal);
        Assert.Contains("ContextMenuStrip", icon, StringComparison.Ordinal);
        Assert.Contains("Strings.Get(\"TrayExit\")", icon, StringComparison.Ordinal);
        Assert.Contains("DoubleClick", icon, StringComparison.Ordinal);
    }

    private static TraySession CreateSession(FakeTrayIcon icon, out Recorder recorder)
    {
        recorder = new Recorder();
        var captured = recorder;
        return new TraySession(
            icon,
            captured.OnHide,
            captured.OnRestore,
            captured.OnExit);
    }

    private static string DesktopFile(params string[] parts)
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return Path.Combine(new[] { current.FullName, "src", "DriverManager.Desktop" }.Concat(parts).ToArray());
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }

    private sealed class Recorder
    {
        public int HideCount { get; private set; }
        public int RestoreCount { get; private set; }
        public int ExitCount { get; private set; }
        public void OnHide() => HideCount++;
        public void OnRestore() => RestoreCount++;
        public void OnExit() => ExitCount++;
    }

    private sealed class FakeTrayIcon : ITrayIcon
    {
        public event EventHandler? RestoreRequested;
        public event EventHandler? ExitRequested;

        public bool IsVisible { get; private set; }
        public bool IsDisposed { get; private set; }

        public void Show() => IsVisible = true;

        public void Hide() => IsVisible = false;

        public void Dispose() => IsDisposed = true;

        public void RaiseRestoreRequested() => RestoreRequested?.Invoke(this, EventArgs.Empty);

        public void RaiseExitRequested() => ExitRequested?.Invoke(this, EventArgs.Empty);
    }
}
