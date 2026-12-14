namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Abstrai o ícone da bandeja para permitir testar o ciclo de vida sem criar
/// recursos nativos do Windows Forms.
/// </summary>
internal interface ITrayIcon : IDisposable
{
    event EventHandler? RestoreRequested;
    event EventHandler? ExitRequested;
    void Show();
    void Hide();
}
