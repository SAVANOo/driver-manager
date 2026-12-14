using DriverManager.Core.Composition;

namespace DriverManager.Tests.Composition;

public sealed class AppServiceGraphTests
{
    [Fact]
    public void Create_ResolvesEveryCoreService()
    {
        using AppServiceGraph graph = AppServiceGraph.Create();

        Assert.NotNull(graph.Repository);
        Assert.NotNull(graph.Scanner);
        Assert.NotNull(graph.RankingEngine);
        Assert.NotNull(graph.ScanCoordinator);
        Assert.NotNull(graph.PrivilegeChecker);
        Assert.NotNull(graph.RestorePointService);
        Assert.NotNull(graph.BackupService);
        Assert.NotNull(graph.Downloader);
        Assert.NotNull(graph.Extractor);
        Assert.NotNull(graph.Installer);
        Assert.NotNull(graph.SignatureValidator);
        Assert.NotNull(graph.Orchestrator);
        Assert.NotNull(graph.PrivacyService);
        Assert.NotNull(graph.RetentionCleanupService);
        Assert.NotNull(graph.ExportService);
        Assert.NotNull(graph.HttpClient);
    }

    [Fact]
    public void Create_ReturnsIsolatedGraphs()
    {
        using AppServiceGraph first = AppServiceGraph.Create();
        using AppServiceGraph second = AppServiceGraph.Create();

        Assert.NotSame(first.Repository, second.Repository);
        Assert.NotSame(first.ExportService, second.ExportService);
        Assert.NotSame(first.HttpClient, second.HttpClient);
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        AppServiceGraph graph = AppServiceGraph.Create();

        graph.Dispose();
        graph.Dispose();
    }
}
