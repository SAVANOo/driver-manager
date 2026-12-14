using System.Windows;
using Microsoft.Win32;

namespace DriverManager.Desktop.Themes;

public static class ThemeManager
{
    public const string DarkPreference = "dark";
    public const string LightPreference = "light";
    public const string SystemPreference = "system";
    public const string HighContrastPreference = "highcontrast";

    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    public static string Preference { get; private set; } = DarkPreference;

    public static string CurrentTheme { get; private set; } = DarkPreference;

    internal static Func<string> WindowsThemeReader { get; set; } = ReadWindowsTheme;

    internal static Func<bool> HighContrastReader { get; set; } = () => SystemParameters.HighContrast;

    public static string NormalizePreference(string? themeName) =>
        themeName?.Trim().ToLowerInvariant() switch
        {
            LightPreference => LightPreference,
            SystemPreference => SystemPreference,
            _ => DarkPreference
        };

    public static string ResolveTheme(string preference)
    {
        if (HighContrastReader())
        {
            return HighContrastPreference;
        }

        string normalized = NormalizePreference(preference);
        return normalized == SystemPreference
            ? NormalizePreference(WindowsThemeReader())
            : normalized;
    }

    public static string ReadWindowsTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            if (key?.GetValue(AppsUseLightThemeValue) is int value)
            {
                return value != 0 ? LightPreference : DarkPreference;
            }
        }
        catch
        {
            // Leitura do registro indisponível: fallback seguro para o tema escuro.
        }

        return DarkPreference;
    }

    public static void ApplyTheme(string themeName)
    {
        string preference = NormalizePreference(themeName);
        Preference = preference;
        ApplyResolvedTheme(ResolveTheme(preference));
    }

    /// <summary>
    /// Reavalia o tema efetivo: modo Alto Contraste do Windows tem prioridade
    /// sobre a preferência salva, e "system" acompanha o tema do Windows.
    /// Retorna true se o tema efetivo mudou.
    /// </summary>
    public static bool RefreshSystemTheme()
    {
        string resolved = ResolveTheme(Preference);
        if (string.Equals(resolved, CurrentTheme, StringComparison.Ordinal))
        {
            return false;
        }

        ApplyResolvedTheme(resolved);
        return true;
    }

    private static void ApplyResolvedTheme(string normalized)
    {
        string uriString = normalized switch
        {
            HighContrastPreference => "Themes/HighContrastTheme.xaml",
            LightPreference => "Themes/LightTheme.xaml",
            _ => "Themes/DarkTheme.xaml"
        };

        CurrentTheme = normalized;

        if (Application.Current is null)
        {
            return;
        }

        ResourceDictionary newDict = new() { Source = new Uri(uriString, UriKind.Relative) };
        var merged = Application.Current.Resources.MergedDictionaries;
        ResourceDictionary? existingTheme = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("HighContrastTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        if (existingTheme is not null)
        {
            int index = merged.IndexOf(existingTheme);
            merged[index] = newDict;
        }
        else
        {
            merged.Insert(0, newDict);
        }
    }
}
