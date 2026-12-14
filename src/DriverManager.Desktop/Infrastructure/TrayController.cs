using System.ComponentModel;
using System.Windows;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Conecta o ciclo de vida da janela WPF ao <see cref="TraySession"/>.
/// </summary>
internal sealed class TrayController : IDisposable
{
    private readonly Window _window;
    private readonly TraySession _session;
    private bool _disposed;

    public TrayController(Window window)
        : this(window, static () => new NotifyIconTrayIcon())
    {
    }

    internal TrayController(Window window, Func<ITrayIcon> iconFactory)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        ArgumentNullException.ThrowIfNull(iconFactory);
        _session = new TraySession(iconFactory(), HideToTray, RestoreWindow, ExitApplication);
        _window.Closing += OnWindowClosing;
    }

    public bool IsExitRequested => _session.IsExitRequested;

    public void HideToTray()
    {
        _window.ShowInTaskbar = false;
        _window.Hide();
    }

    public void RestoreWindow()
    {
        _window.ShowInTaskbar = true;
        if (!_window.IsVisible)
        {
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _window.Closing -= OnWindowClosing;
        _session.Dispose();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_session.HandleWindowClosing())
        {
            e.Cancel = true;
        }
    }

    private void ExitApplication()
    {
        _window.Close();
        System.Windows.Application.Current?.Shutdown();
    }
}
