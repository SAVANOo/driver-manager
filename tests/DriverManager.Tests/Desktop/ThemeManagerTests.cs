using DriverManager.Core.Settings;
using DriverManager.Desktop.Themes;

namespace DriverManager.Tests.Desktop;

[Collection("ThemeManager")]
public sealed class ThemeManagerTests : IDisposable
{
    private readonly Func<string> _originalReader = ThemeManager.WindowsThemeReader;
    private readonly Func<bool> _originalHighContrastReader = ThemeManager.HighContrastReader;

    public ThemeManagerTests()
    {
        ThemeManager.HighContrastReader = static () => false;
    }

    public void Dispose()
    {
        ThemeManager.WindowsThemeReader = _originalReader;
        ThemeManager.HighContrastReader = _originalHighContrastReader;
        ThemeManager.ApplyTheme("dark");
    }

    [Theory]
    [InlineData("dark", "dark")]
    [InlineData("light", "light")]
    [InlineData("system", "system")]
    [InlineData(" SYSTEM ", "system")]
    [InlineData("desconhecido", "dark")]
    [InlineData(null, "dark")]
    public void NormalizePreference_MapsSupportedValues(string? input, string expected)
    {
        Assert.Equal(expected, ThemeManager.NormalizePreference(input));
    }

    [Fact]
    public void ApplyTheme_SystemResolvesFromWindowsTheme()
    {
        ThemeManager.WindowsThemeReader = () => "light";

        ThemeManager.ApplyTheme("system");

        Assert.Equal("system", ThemeManager.Preference);
        Assert.Equal("light", ThemeManager.CurrentTheme);
    }

    [Fact]
    public void RefreshSystemTheme_UpdatesLiveOnlyWhenPreferenceIsSystem()
    {
        string windowsTheme = "dark";
        ThemeManager.WindowsThemeReader = () => windowsTheme;

        ThemeManager.ApplyTheme("system");
        Assert.Equal("dark", ThemeManager.CurrentTheme);

        windowsTheme = "light";
        Assert.True(ThemeManager.RefreshSystemTheme());
        Assert.Equal("light", ThemeManager.CurrentTheme);

        ThemeManager.ApplyTheme("dark");
        windowsTheme = "light";
        Assert.False(ThemeManager.RefreshSystemTheme());
        Assert.Equal("dark", ThemeManager.CurrentTheme);
    }

    [Fact]
    public async Task SystemThemePreference_PersistsInSettingsJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dm-theme-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string path = Path.Combine(tempDir, "settings.json");
            var store = new JsonSettingsStore(path);
            await store.SaveAsync(new AppSettings { Theme = "system" });

            AppSettings reloaded = await store.LoadAsync();
            Assert.Equal("system", reloaded.Theme);
            Assert.Contains("\"Theme\": \"system\"", await File.ReadAllTextAsync(path));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void SettingsCombo_OffersThreeThemeOptions()
    {
        string xaml = File.ReadAllText(DesktopFile("MainWindow.xaml"));

        Assert.Contains("<ComboBoxItem Content=\"Escuro (Obsidian Crimson)\" Tag=\"dark\" />", xaml, StringComparison.Ordinal);
        Assert.Contains("<ComboBoxItem Content=\"Claro (Crimson Light)\" Tag=\"light\" />", xaml, StringComparison.Ordinal);
        Assert.Contains("<ComboBoxItem Content=\"Seguir o sistema\" Tag=\"system\" />", xaml, StringComparison.Ordinal);
    }

    private static string DesktopFile(string fileName)
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return Path.Combine(current.FullName, "src", "DriverManager.Desktop", fileName);
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Root not found.");
    }
}
