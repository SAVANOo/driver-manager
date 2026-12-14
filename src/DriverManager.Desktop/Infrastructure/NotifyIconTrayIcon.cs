using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Implementação real do ícone de bandeja usando <see cref="NotifyIcon"/> com
/// menu "Abrir"/"Sair" e restauração por duplo-clique.
/// </summary>
internal sealed class NotifyIconTrayIcon : ITrayIcon
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly Icon _icon;
    private bool _disposed;

    public event EventHandler? RestoreRequested;
    public event EventHandler? ExitRequested;

    public NotifyIconTrayIcon()
    {
        _menu = new ContextMenuStrip();

        var openItem = new ToolStripMenuItem(Strings.Get("TrayOpen"));
        openItem.Click += OnOpenClicked;
        var exitItem = new ToolStripMenuItem(Strings.Get("TrayExit"));
        exitItem.Click += OnExitClicked;

        _menu.Items.Add(openItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _icon = LoadAppIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = Strings.Get("TrayTooltip"),
            ContextMenuStrip = _menu,
            Visible = false
        };
        _notifyIcon.DoubleClick += OnDoubleClick;
    }

    public void Show() => _notifyIcon.Visible = true;

    public void Hide() => _notifyIcon.Visible = false;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.DoubleClick -= OnDoubleClick;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

    private void OnOpenClicked(object? sender, EventArgs e) => RestoreRequested?.Invoke(this, EventArgs.Empty);

    private void OnExitClicked(object? sender, EventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);

    private void OnDoubleClick(object? sender, EventArgs e) => RestoreRequested?.Invoke(this, EventArgs.Empty);

    private static Icon LoadAppIcon()
    {
        try
        {
            string? executable = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                Icon? extracted = Icon.ExtractAssociatedIcon(executable);
                if (extracted is not null)
                {
                    return extracted;
                }
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or ArgumentException)
        {
            // Fallback para o ícone padrão do sistema se o executável não tiver ícone acessível.
        }

        return (Icon)SystemIcons.Application.Clone();
    }
}
