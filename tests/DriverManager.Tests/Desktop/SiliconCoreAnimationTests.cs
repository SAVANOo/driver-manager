using DriverManager.Desktop.Themes;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante a assinatura animada Silicon Core (UI-06): ciclo <= 1.2s, respeito a
/// SystemParameters.ClientAreaAnimation e uso no scan e no splash.
/// </summary>
public sealed class SiliconCoreAnimationTests
{
    [Fact]
    public void AnimationDuration_IsWithinApprovedLimit()
    {
        Assert.True(
            SiliconCoreMark.AnimationDuration <= TimeSpan.FromSeconds(1.2),
            $"Duração {SiliconCoreMark.AnimationDuration} excede 1.2s.");
        Assert.True(SiliconCoreMark.AnimationDuration > TimeSpan.Zero);
    }

    [Fact]
    public void Animation_RespectsClientAreaAnimation()
    {
        string source = File.ReadAllText(DesktopFile("Themes", "SiliconCoreMark.cs"));

        Assert.Contains("SystemParameters.ClientAreaAnimation", source, StringComparison.Ordinal);
        Assert.Contains("SystemParameters.StaticPropertyChanged", source, StringComparison.Ordinal);
        Assert.Contains("Shape.StrokeDashOffsetProperty", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Animation_IsUsedInScanAndSplash()
    {
        string mainWindow = File.ReadAllText(DesktopFile("MainWindow.xaml"));
        string mainCodeBehind = File.ReadAllText(DesktopFile("MainWindow.xaml.cs"));
        string splash = File.ReadAllText(DesktopFile("SplashWindow.xaml"));
        string splashCodeBehind = File.ReadAllText(DesktopFile("SplashWindow.xaml.cs"));

        Assert.Contains("<themes:SiliconCoreMark x:Name=\"ScanLoader\"", mainWindow, StringComparison.Ordinal);
        Assert.Contains("ScanLoader.Start()", mainCodeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("RadarRotate", mainWindow, StringComparison.Ordinal);
        Assert.Contains("<themes:SiliconCoreMark x:Name=\"SplashLoader\"", splash, StringComparison.Ordinal);
        Assert.Contains("SplashLoader.Start()", splashCodeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void DesignPreview_ShowsSiliconCoreStrokeDashOffsetInScanAndSplash()
    {
        string preview = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "design-preview.html"));

        Assert.Contains("stroke-dashoffset", preview, StringComparison.Ordinal);
        Assert.Contains("silicon-core-trace 1.1s", preview, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", preview, StringComparison.Ordinal);
        Assert.True(
            CountOccurrences(preview, "class=\"silicon-core-loader\"") >= 2,
            "A assinatura Silicon Core deve aparecer no scan e no splash do preview.");
        Assert.DoesNotContain("radar-spin", preview, StringComparison.Ordinal);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string DesktopFile(params string[] relativeParts)
    {
        string path = FindRepositoryRoot();
        path = Path.Combine(path, "src", "DriverManager.Desktop");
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
