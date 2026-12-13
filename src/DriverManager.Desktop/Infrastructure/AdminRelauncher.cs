using System.Diagnostics;
using System.Windows;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Reinicia o app elevado (opcional). A elevação por operação já cobre o fluxo
/// normal; este helper mantém a ação de bandeja/configurações fora do code-behind.
/// </summary>
internal static class AdminRelauncher
{
    public static bool TryRestartElevated(out Exception? error)
    {
        error = null;
        string? executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = executablePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            Application.Current.Shutdown();
            return true;
        }
        catch (Exception ex)
        {
            error = ex;
            return false;
        }
    }
}
