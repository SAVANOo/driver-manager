using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Garante instância única do app (evita duas escritas concorrentes no SQLite) e
/// traz a janela existente para frente quando uma segunda execução é tentada.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\DriverManager.SingleInstance";
    private Mutex? _mutex;

    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);

        if (!createdNew)
        {
            _mutex.Dispose();
            _mutex = null;
        }

        return createdNew;
    }

    public static void FocusExistingInstance()
    {
        Process? current = Process.GetCurrentProcess();
        foreach (Process process in Process.GetProcessesByName(current.ProcessName))
        {
            if (process.Id == current.Id || process.MainWindowHandle == IntPtr.Zero)
            {
                process.Dispose();
                continue;
            }

            ShowWindow(process.MainWindowHandle, SwRestore);
            SetForegroundWindow(process.MainWindowHandle);
            process.Dispose();
            return;
        }
    }

    public void Dispose()
    {
        if (_mutex is null)
        {
            return;
        }

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Mutex já liberado.
        }

        _mutex.Dispose();
        _mutex = null;
    }

    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
