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
    public void AppStartup_PreparesThemeBeforeMainWindowAndDoesNotAwaitScan()
    {
        string app = File.ReadAllText(DesktopFile("App.xaml.cs"));

        int loadSettings = app.IndexOf("settingsStore.LoadAsync()", StringComparison.Ordinal);
        int applyTheme = app.IndexOf("ThemeManager.ApplyTheme(settings.Theme)", StringComparison.Ordinal);
        int createMain = app.IndexOf("GetRequiredService<MainWindow>()", StringComparison.Ordinal);
        int showMain = app.IndexOf("mainWindow.Show()", StringComparison.Ordinal);

        Assert.True(loadSettings >= 0 && loadSettings < applyTheme, "Tema deve ser aplicado depois de carregar settings.");
        Assert.True(applyTheme < createMain && createMain < showMain, "Tema aplicado antes de mostrar a janela principal (sem flicker).");
        Assert.Contains("BuildServiceProvider()", app, StringComparison.Ordinal);
        Assert.DoesNotContain("new SplashWindow()", app, StringComparison.Ordinal);
        Assert.DoesNotContain("InitializeAsync", app, StringComparison.Ordinal);
        Assert.DoesNotContain("RunScanAsync", app, StringComparison.Ordinal);
    }

    [Fact]
    public void MainWindow_SplashOverlayUsesBudgetAndSiliconCoreMark()
    {
        string xaml = File.ReadAllText(DesktopFile("MainWindow.xaml"));
        string codeBehind = File.ReadAllText(DesktopFile("MainWindow.xaml.cs"));

        Assert.Contains("x:Name=\"SplashOverlay\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:SiliconCoreMark x:Name=\"SplashLoader\"", xaml, StringComparison.Ordinal);
        Assert.Contains("SplashLoader.Start()", codeBehind, StringComparison.Ordinal);
        Assert.Contains("SplashLoader.Stop()", codeBehind, StringComparison.Ordinal);
        Assert.Contains("SplashSchedule.CloseDelayAfter", codeBehind, StringComparison.Ordinal);
        Assert.Contains("SplashOverlay.Visibility = Visibility.Collapsed", codeBehind, StringComparison.Ordinal);
        Assert.Contains("SplashSchedule.IsWithinBudget", codeBehind, StringComparison.Ordinal);
        Assert.Contains("_vm.StartBackgroundScan()", codeBehind, StringComparison.Ordinal);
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
