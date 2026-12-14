using System.Runtime.InteropServices;
using System.Windows;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Retângulo em pixels físicos de tela usado no hit-test não-cliente (HTMAXBUTTON).
/// </summary>
internal readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
{
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    public static ScreenRect FromPoints(Point topLeft, Point bottomRight) => new(
        (int)Math.Round(topLeft.X),
        (int)Math.Round(topLeft.Y),
        (int)Math.Round(bottomRight.X),
        (int)Math.Round(bottomRight.Y));
}

/// <summary>
/// Retângulo maximizado relativo à origem do monitor, já respeitando a área útil
/// (ou seja, excluindo a taskbar em qualquer monitor e posição).
/// </summary>
internal readonly record struct MaximizePlacement(int X, int Y, int Width, int Height);

/// <summary>
/// Interop e geometria pura do WindowChrome (UI-12):
/// - WM_GETMINMAXINFO limitado à área útil do monitor atual (1 ou 2 monitores);
/// - WM_NCHITTEST devolvendo HTMAXBUTTON para habilitar Snap Layouts no hover;
/// - duplo-clique na legenda alternando maximizado/restaurado.
/// </summary>
internal static class WindowChromeInterop
{
    public const int WmGetMinMaxInfo = 0x0024;
    public const int WmNcHitTest = 0x0084;
    public const int WmNcLButtonDblClk = 0x00A3;
    public const int HtCaption = 2;
    public const int HtMaxButton = 8;
    public const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeMonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeMinMaxInfo
    {
        public NativePoint Reserved;
        public NativePoint MaxSize;
        public NativePoint MaxPosition;
        public NativePoint MinTrackSize;
        public NativePoint MaxTrackSize;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref NativeMonitorInfo lpmi);

    /// <summary>
    /// Calcula o retângulo de maximização dentro da área útil do monitor.
    /// ptMaxPosition é relativo à origem do monitor, por isso usa a diferença
    /// entre a área útil e o retângulo completo do monitor (positiva em qualquer borda).
    /// </summary>
    public static MaximizePlacement ComputeMaximizePlacement(NativeRect monitor, NativeRect work) => new(
        Math.Abs(work.Left - monitor.Left),
        Math.Abs(work.Top - monitor.Top),
        Math.Max(0, work.Right - work.Left),
        Math.Max(0, work.Bottom - work.Top));

    public static WindowState ToggleMaximizeState(WindowState current) =>
        current == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    public static int LParamX(IntPtr lParam) => unchecked((short)((long)lParam & 0xFFFF));

    public static int LParamY(IntPtr lParam) => unchecked((short)(((long)lParam >> 16) & 0xFFFF));
}
