using System.Windows;
using System.Windows.Controls;

namespace DriverManager.Desktop.Themes;

/// <summary>
/// Aplica cores/visibilidade do selo de privilégio sem espalhar lógica na View.
/// </summary>
internal static class PrivilegeVisuals
{
    public static void Apply(Border badgeBorder, TextBlock badgeText, bool isAdministrator)
    {
        badgeBorder.SetResourceReference(
            Border.BackgroundProperty,
            isAdministrator ? "OkSoftBrush" : "WarnSoftBrush");
        badgeText.SetResourceReference(
            TextBlock.ForegroundProperty,
            isAdministrator ? "OkBrush" : "WarnBrush");
    }
}
