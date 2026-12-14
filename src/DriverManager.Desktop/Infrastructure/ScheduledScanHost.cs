using DriverManager.Core.Catalog;
using DriverManager.Core.Composition;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Settings;
using DriverManager.Core.System;

namespace DriverManager.Desktop.Infrastructure;

/// <summary>
/// Executes the opt-in periodic verification silently when the desktop executable is
/// launched by Windows Task Scheduler with <c>--scheduled-scan</c>.
/// </summary>
internal static class ScheduledScanHost
{
    public static async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var settingsStore = new JsonSettingsStore();
            AppSettings settings = await settingsStore.LoadAsync(cancellationToken);
            RankingPolicy policy = string.Equals(settings.RankingPolicy, "LatestFirst", StringComparison.OrdinalIgnoreCase)
                ? RankingPolicy.LatestFirst
                : RankingPolicy.StabilityFirst;

            using AppServiceGraph services = AppServiceGraph.Create();
            await services.Repository.InitializeAsync(cancellationToken);

            IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
                new ScanSourceOptions(
                    OnlineWua: settings.OnlineWua,
                    IncludeCatalog: settings.IncludeCatalog,
                    IncludeGames: true),
                services.Repository);

            ScanCoordinatorResult result = await services.ScanCoordinator.ScanAsync(
                providers,
                policy,
                cancellationToken: cancellationToken);

            AppLog.Info(
                "scan.scheduled",
                "Verificação periódica agendada concluída.",
                new Dictionary<string, object?>
                {
                    ["devices"] = result.Inventory.Count,
                    ["candidates"] = result.Candidates.Count,
                    ["policy"] = policy.ToString()
                });
            return 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            AppLog.Error("scan.scheduled", "Falha na verificação periódica agendada.", ex);
            return 1;
        }
    }
}
