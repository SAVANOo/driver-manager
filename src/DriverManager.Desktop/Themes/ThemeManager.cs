using System.Windows;

namespace DriverManager.Desktop.Themes;

public static class ThemeManager
{
    public static string CurrentTheme { get; private set; } = "dark";

    public static void ApplyTheme(string themeName)
    {
        string normalized = string.Equals(themeName, "light", StringComparison.OrdinalIgnoreCase)
            ? "light"
            : "dark";

        string uriString = normalized == "light"
            ? "Themes/LightTheme.xaml"
            : "Themes/DarkTheme.xaml";

        ResourceDictionary newDict = new() { Source = new Uri(uriString, UriKind.Relative) };

        if (Application.Current is null)
        {
            return;
        }

        var merged = Application.Current.Resources.MergedDictionaries;
        ResourceDictionary? existingTheme = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        if (existingTheme is not null)
        {
            int index = merged.IndexOf(existingTheme);
            merged[index] = newDict;
        }
        else
        {
            merged.Insert(0, newDict);
        }

        CurrentTheme = normalized;
    }
}
