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
