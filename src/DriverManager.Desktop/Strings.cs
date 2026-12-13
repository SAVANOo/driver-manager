using System.Globalization;
using System.Windows;

namespace DriverManager.Desktop;

/// <summary>
/// Acesso às strings de UI centralizadas em <c>Themes/Strings.xaml</c>. Alterar o
/// recurso reflete imediatamente na interface, sem recompilar textos espalhados.
/// </summary>
internal static class Strings
{
    public static string Get(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);
}
