using System.Windows;
using DriverManager.Desktop.Infrastructure;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Cobre a geometria e o wiring do WindowChrome (UI-12):
/// maximização dentro da área útil (taskbar preservada em 1 e 2 monitores),
/// hit-test HTMAXBUTTON para Snap Layouts e duplo-clique no título.
/// </summary>
public sealed class WindowChromeTests
{
    [Fact]
    public void ComputeMaximizePlacement_PrimaryMonitorWithBottomTaskbar_ExcludesTaskbar()
    {
        var monitor = new WindowChromeInterop.NativeRect { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
        var work = new WindowChromeInterop.NativeRect { Left = 0, Top = 0, Right = 1920, Bottom = 1032 };

        MaximizePlacement placement = WindowChromeInterop.ComputeMaximizePlacement(monitor, work);

        Assert.Equal(new MaximizePlacement(0, 0, 1920, 1032), placement);
    }

    [Fact]
    public void ComputeMaximizePlacement_SecondaryMonitorWithLeftTaskbar_KeepsOffsetAndWorkArea()
    {
        var monitor = new WindowChromeInterop.NativeRect { Left = -1920, Top = 0, Right = 0, Bottom = 1080 };
        var work = new WindowChromeInterop.NativeRect { Left = -1860, Top = 0, Right = 0, Bottom = 1080 };

        MaximizePlacement placement = WindowChromeInterop.ComputeMaximizePlacement(monitor, work);

        Assert.Equal(new MaximizePlacement(60, 0, 1860, 1080), placement);
    }

    [Fact]
    public void ComputeMaximizePlacement_SecondaryMonitorBelowPrimary_UsesMonitorRelativeOffset()
    {
        var monitor = new WindowChromeInterop.NativeRect { Left = 0, Top = 1080, Right = 2560, Bottom = 2520 };
        var work = new WindowChromeInterop.NativeRect { Left = 0, Top = 1080, Right = 2560, Bottom = 2460 };

        MaximizePlacement placement = WindowChromeInterop.ComputeMaximizePlacement(monitor, work);

        Assert.Equal(new MaximizePlacement(0, 0, 2560, 1380), placement);
    }

    [Fact]
    public void ScreenRect_Contains_OnlyHitsMaximizeButtonBounds()
    {
        var rect = ScreenRect.FromPoints(new Point(1100, 10), new Point(1138, 42));

        Assert.True(rect.Contains(1100, 10));
        Assert.True(rect.Contains(1120, 20));
        Assert.False(rect.Contains(1138, 20));
        Assert.False(rect.Contains(1099, 20));
        Assert.False(rect.Contains(1120, 42));
    }

    [Fact]
    public void ToggleMaximizeState_AlternatesBetweenNormalAndMaximized()
    {
        WindowState first = WindowChromeInterop.ToggleMaximizeState(WindowState.Normal);
        WindowState second = WindowChromeInterop.ToggleMaximizeState(first);

        Assert.Equal(WindowState.Maximized, first);
        Assert.Equal(WindowState.Normal, second);
    }

    [Fact]
    public void LParamCoordinates_DecodeNegativeMultimonitorPoint()
    {
        int x = -1500;
        int y = 240;
        long lParam = (long)(ushort)(short)x | ((long)(ushort)(short)y << 16);

        Assert.Equal(x, WindowChromeInterop.LParamX(new IntPtr(lParam)));
        Assert.Equal(y, WindowChromeInterop.LParamY(new IntPtr(lParam)));
    }

    [Fact]
    public void MainWindow_WiresWorkAreaSnapLayoutsAndTitleDoubleClick()
    {
        string root = FindRepositoryRoot();
        string xaml = File.ReadAllText(Path.Combine(root, "src", "DriverManager.Desktop", "MainWindow.xaml"));
        string code = File.ReadAllText(Path.Combine(root, "src", "DriverManager.Desktop", "MainWindow.xaml.cs"));

        Assert.Contains("x:Name=\"MaximizeRestoreButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("WindowChromeInterop.WmGetMinMaxInfo", code, StringComparison.Ordinal);
        Assert.Contains("ApplyWorkAreaMaximize", code, StringComparison.Ordinal);
        Assert.Contains("WindowChromeInterop.WmNcHitTest", code, StringComparison.Ordinal);
        Assert.Contains("WindowChromeInterop.HtMaxButton", code, StringComparison.Ordinal);
        Assert.Contains("WindowChromeInterop.WmNcLButtonDblClk", code, StringComparison.Ordinal);
        Assert.Contains("WindowChromeInterop.HtCaption", code, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
