using System.Globalization;
using System.Text.RegularExpressions;
using DriverManager.Desktop.Themes;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante os skeleton loaders (UI-07): presentes nas 3 telas, com altura igual
/// à linha real e respeito a SystemParameters.ClientAreaAnimation.
/// </summary>
public sealed class SkeletonLoaderTests
{
    [Fact]
    public void MainWindow_BindsSkeletonLoadersInScannerInventoryAndHistory()
    {
        string xaml = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "MainWindow.xaml"));

        Assert.Contains("IsScanSkeletonVisible", xaml, StringComparison.Ordinal);
        Assert.Contains("IsInventorySkeletonVisible", xaml, StringComparison.Ordinal);
        Assert.Contains("IsHistorySkeletonVisible", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:SkeletonList x:Name=\"ScanSkeleton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:SkeletonList x:Name=\"InventorySkeleton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:SkeletonList x:Name=\"HistorySkeleton\"", xaml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ScanSkeleton", 64)]
    [InlineData("InventorySkeleton", 46)]
    [InlineData("HistorySkeleton", 60)]
    public void SkeletonRowHeight_MatchesFinalContentHeight(string skeletonName, int expectedHeight)
    {
        string xaml = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "MainWindow.xaml"));

        Match skeleton = Regex.Match(
            xaml,
            $"<themes:SkeletonList x:Name=\"{skeletonName}\"[\\s\\S]*?RowHeight=\"(?<height>\\d+)\"");
        Assert.True(skeleton.Success, $"Skeleton {skeletonName} não encontrado no XAML.");
        Assert.Equal(expectedHeight, int.Parse(skeleton.Groups["height"].Value, CultureInfo.InvariantCulture));

        Assert.Contains($"Height=\"{expectedHeight}\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void SkeletonList_PulsesOnlyWhenClientAreaAnimationIsEnabled()
    {
        string source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "Themes", "SkeletonList.cs"));

        Assert.Contains("SystemParameters.ClientAreaAnimation", source, StringComparison.Ordinal);
        Assert.Contains("SystemParameters.StaticPropertyChanged", source, StringComparison.Ordinal);
        Assert.Contains("DoubleAnimation", source, StringComparison.Ordinal);
        Assert.True(SkeletonList.PulseDuration <= TimeSpan.FromSeconds(1.2));
    }

    [Fact]
    public void DesignPreview_DocumentsAllThreeSkeletonSurfaces()
    {
        string preview = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "design-preview.html"));

        Assert.Contains("data-skeleton=\"scanner\"", preview, StringComparison.Ordinal);
        Assert.Contains("data-skeleton=\"inventory\"", preview, StringComparison.Ordinal);
        Assert.Contains("data-skeleton=\"history\"", preview, StringComparison.Ordinal);
        Assert.Contains("skeleton-pulse", preview, StringComparison.Ordinal);
        Assert.Contains("height: 64px", preview, StringComparison.Ordinal);
        Assert.Contains("height: 60px", preview, StringComparison.Ordinal);
        Assert.Contains("height: 46px", preview, StringComparison.Ordinal);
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
