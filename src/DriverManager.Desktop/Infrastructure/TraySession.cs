namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Decide o comportamento da janela quando o app vive na bandeja: fechar oculta
/// (não encerra), abrir/duplo-clique restaura e "Sair" encerra explicitamente.
/// </summary>
internal sealed class TraySession : IDisposable
{
    private readonly ITrayIcon _icon;
    private readonly Action _hideToTray;
    private readonly Action _restoreWindow;
    private readonly Action _exitApplication;
    private bool _disposed;

    public bool IsExitRequested { get; private set; }

    public TraySession(
        ITrayIcon icon,
        Action hideToTray,
        Action restoreWindow,
        Action exitApplication)
    {
        _icon = icon ?? throw new ArgumentNullException(nameof(icon));
        _hideToTray = hideToTray ?? throw new ArgumentNullException(nameof(hideToTray));
        _restoreWindow = restoreWindow ?? throw new ArgumentNullException(nameof(restoreWindow));
        _exitApplication = exitApplication ?? throw new ArgumentNullException(nameof(exitApplication));

        _icon.RestoreRequested += OnRestoreRequested;
        _icon.ExitRequested += OnExitRequested;
        _icon.Show();
    }

    /// <summary>
    /// Retorna <c>true</c> quando o fechamento deve ser cancelado para manter o
    /// processo vivo na bandeja.
    /// </summary>
    public bool HandleWindowClosing()
    {
        if (IsExitRequested)
        {
            return false;
        }

        _hideToTray();
        return true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _icon.RestoreRequested -= OnRestoreRequested;
        _icon.ExitRequested -= OnExitRequested;
        _icon.Dispose();
    }

    private void OnRestoreRequested(object? sender, EventArgs e)
    {
        if (!IsExitRequested)
        {
            _restoreWindow();
        }
    }

    private void OnExitRequested(object? sender, EventArgs e)
    {
        if (IsExitRequested)
        {
            return;
        }

        IsExitRequested = true;
        _icon.Hide();
        _exitApplication();
    }
}
