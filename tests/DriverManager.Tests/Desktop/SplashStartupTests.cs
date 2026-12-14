using DriverManager.Desktop.Infrastructure;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante o ciclo do splash (UI-08): mínimo visível sem flicker, máximo abaixo
/// de 800ms e inicialização do scan assíncrono fora do bloqueio do splash.
/// </summary>
public sealed class SplashStartupTests
{
    [Fact]
    public void Budget_KeepsSplashBelowColdStartLimit()
    {
        Assert.Equal(300, SplashSchedule.MinimumVisibleMilliseconds);
        Assert.Equal(750, SplashSchedule.MaximumVisibleMilliseconds);
        Assert.True(SplashSchedule.MinimumVisible > TimeSpan.Zero);
        Assert.True(SplashSchedule.MaximumVisible < TimeSpan.FromMilliseconds(800));
        Assert.True(SplashSchedule.MaximumVisible > SplashSchedule.MinimumVisible);
        Assert.True(SplashSchedule.IsWithinBudget(TimeSpan.FromMilliseconds(749)));
        Assert.False(SplashSchedule.IsWithinBudget(TimeSpan.FromMilliseconds(800)));
    }

    [Theory]
    [InlineData(-50, 300)]
    [InlineData(0, 300)]
    [InlineData(100, 200)]
    [InlineData(299, 1)]
    [InlineData(300, 0)]
    [InlineData(600, 0)]
    [InlineData(750, 0)]
    [InlineData(1200, 0)]
    public void CloseDelayAfter_PadsToMinimumAndNeverExceedsMaximum(int elapsedMs, int expectedMs)
    {
        TimeSpan delay = SplashSchedule.CloseDelayAfter(TimeSpan.FromMilliseconds(elapsedMs));

        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), delay);
    }

    [Fact]
    public void AppStartup_PreparesThemeBeforeSplashAndDoesNotAwaitScan()
    {
        string app = File.ReadAllText(DesktopFile("App.xaml.cs"));

        int loadSettings = app.IndexOf("settingsStore.LoadAsync()", StringComparison.Ordinal);
        int applyTheme = app.IndexOf("ThemeManager.ApplyTheme(settings.Theme)", StringComparison.Ordinal);
        int createSplash = app.IndexOf("new SplashWindow()", StringComparison.Ordinal);
        int showSplash = app.IndexOf("splash.Show()", StringComparison.Ordinal);
        int createMain = app.IndexOf("GetRequiredService<MainWindow>()", StringComparison.Ordinal);
        int showMain = app.IndexOf("mainWindow?.Show()", StringComparison.Ordinal);
        int closeSplash = app.LastIndexOf("splash.Close()", StringComparison.Ordinal);

        Assert.True(loadSettings >= 0 && loadSettings < applyTheme, "Tema deve ser aplicado depois de carregar settings.");
        Assert.True(applyTheme < createSplash, "Tema deve ser aplicado antes de criar o splash (sem flicker).");
        Assert.True(createSplash < showSplash && showSplash < createMain, "Splash deve aparecer antes de montar a janela principal.");
        Assert.True(createMain < closeSplash && closeSplash < showMain, "Splash deve fechar antes de renderizar a janela principal para caber no orçamento.");
        Assert.True(app.IndexOf("MainWindow = mainWindow", StringComparison.Ordinal) < closeSplash, "MainWindow deve ser registrada antes de fechar o splash.");
        Assert.Contains("BuildServiceProvider()", app, StringComparison.Ordinal);
        Assert.Contains("SplashSchedule.CloseDelayAfter", app, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.Yield(DispatcherPriority.Render)", app, StringComparison.Ordinal);
        Assert.Contains("SplashSchedule.IsWithinBudget", app, StringComparison.Ordinal);
        Assert.DoesNotContain("InitializeAsync", app, StringComparison.Ordinal);
        Assert.DoesNotContain("RunScanAsync", app, StringComparison.Ordinal);
    }

    [Fact]
    public void SplashWindow_DoesNotStealFocusAndStartsSiliconCoreMark()
    {
        string xaml = File.ReadAllText(DesktopFile("SplashWindow.xaml"));
        string codeBehind = File.ReadAllText(DesktopFile("SplashWindow.xaml.cs"));

        Assert.Contains("ShowActivated=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ShowInTaskbar=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Loaded += (_, _) => SplashLoader.Start();", codeBehind, StringComparison.Ordinal);
        Assert.Contains("Closed += (_, _) => SplashLoader.Stop();", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void MainWindow_ScanProgressBindingIsOneWaySoAsyncScanDoesNotCrash()
    {
        string xaml = File.ReadAllText(DesktopFile("MainWindow.xaml"));

        Assert.Contains("Value=\"{Binding ScanPercent, Mode=OneWay}\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void StyleGuideAndPreview_DocumentSplashBudget()
    {
        string guide = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md"));
        string preview = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "design-preview.html"));

        Assert.Contains("300–750ms", guide, StringComparison.Ordinal);
        Assert.Contains("< 800ms", guide, StringComparison.Ordinal);
        Assert.Contains("300–750ms", preview, StringComparison.Ordinal);
        Assert.Contains("&lt; 800ms", preview, StringComparison.Ordinal);
    }

    private static string DesktopFile(params string[] relativeParts)
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
        foreach (string part in relativeParts)
        {
            path = Path.Combine(path, part);
        }

        return path;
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
