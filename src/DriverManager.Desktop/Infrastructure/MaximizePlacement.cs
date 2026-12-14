using System.Runtime.InteropServices;
using System.Windows;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Retângulo maximizado relativo à origem do monitor, já respeitando a área útil
/// (ou seja, excluindo a taskbar em qualquer monitor e posição).
/// </summary>
internal readonly record struct MaximizePlacement(int X, int Y, int Width, int Height);
