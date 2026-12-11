using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Core.Catalog;

public sealed record ScanProgress(
    string Stage,
    int Percentage,
    int DevicesScanned,
    int TotalDevices);

public sealed record ScanCoordinatorResult(
    IReadOnlyList<DeviceInventoryItem> Inventory,
    IReadOnlyList<DriverCandidate> Candidates);

/// <summary>
/// Coordinates parallel hardware scanning and incremental catalog provider queries with live progress reporting.
/// </summary>
public sealed class DriverScanCoordinator
{
    private readonly IHardwareScanner _scanner;
    private readonly IStateRepository _repository;
    private readonly IVersionRankingEngine _rankingEngine;

    public DriverScanCoordinator(
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _rankingEngine = rankingEngine ?? throw new ArgumentNullException(nameof(rankingEngine));
    }

    public async Task<ScanCoordinatorResult> ScanAsync(
        IReadOnlyList<IDriverCatalogProvider> providers,
        RankingPolicy policy,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default,
        Action<ScanCoordinatorResult>? onPartialResult = null)
    {
        progress?.Report(new ScanProgress("Enumerando barramento PnP e drivers instalados...", 12, 0, 0));

        Task<IReadOnlyList<DeviceInventoryItem>> inventoryTask = _scanner.ScanAsync(cancellationToken);
        Task<IReadOnlyList<IgnoredUpdate>> ignoredTask = _repository.GetIgnoredAsync(cancellationToken);
        await Task.WhenAll(inventoryTask, ignoredTask);

        IReadOnlyList<DeviceInventoryItem> inventory = inventoryTask.Result;
        var ignoredKeys = ignoredTask.Result
            .Select(static i => i.TargetKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        onPartialResult?.Invoke(new ScanCoordinatorResult(inventory, Array.Empty<DriverCandidate>()));

        if (providers.Count == 0)
        {
            progress?.Report(new ScanProgress("Verificação concluída.", 100, inventory.Count, inventory.Count));
            return new ScanCoordinatorResult(inventory, Array.Empty<DriverCandidate>());
        }

        progress?.Report(new ScanProgress(
            $"Inventário concluído ({inventory.Count} dispositivos). Consultando fontes...",
            35,
            inventory.Count,
            inventory.Count));

        var pendingTasks = providers
            .Select(p => NamedSearchAsync(p, inventory, cancellationToken))
            .ToList();

        var allPackages = new List<DriverPackage>();
        int completedCount = 0;
        int totalProviders = providers.Count;
        IReadOnlyList<DriverCandidate> latestCandidates = Array.Empty<DriverCandidate>();

        while (pendingTasks.Count > 0)
        {
            Task<(ProviderSource Source, IReadOnlyList<DriverPackage> Packages)> finished = await Task.WhenAny(pendingTasks);
            pendingTasks.Remove(finished);

            (ProviderSource source, IReadOnlyList<DriverPackage> found) = await finished;
            allPackages.AddRange(found);
            completedCount++;

            latestCandidates = _rankingEngine.Evaluate(inventory, allPackages, ignoredKeys, policy);
            onPartialResult?.Invoke(new ScanCoordinatorResult(inventory, latestCandidates));

            int pct = 35 + (int)Math.Round((completedCount / (double)totalProviders) * 60.0);
            string sourceLabel = FormatSourceLabel(source);
            string stageText = completedCount < totalProviders
                ? $"{sourceLabel} concluído ({latestCandidates.Count} pendência(s) até agora)..."
                : "Classificando compatibilidade e prioridade...";

            progress?.Report(new ScanProgress(stageText, pct, inventory.Count, inventory.Count));
        }

        progress?.Report(new ScanProgress(
            $"Verificação concluída ({latestCandidates.Count} pendência(s)).",
            100,
            inventory.Count,
            inventory.Count));

        return new ScanCoordinatorResult(inventory, latestCandidates);
    }

    private static string FormatSourceLabel(ProviderSource source) => source switch
    {
        ProviderSource.WindowsUpdate => "Windows Update",
        ProviderSource.MicrosoftUpdateCatalog => "Microsoft Update Catalog",
        ProviderSource.GameRuntime => "Componentes de Jogos (Winget)",
        _ => source.ToString()
    };

    private static async Task<(ProviderSource Source, IReadOnlyList<DriverPackage> Packages)> NamedSearchAsync(
        IDriverCatalogProvider provider,
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<DriverPackage> result = await provider.SearchAsync(inventory, cancellationToken);
            return (provider.Source, result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return (provider.Source, Array.Empty<DriverPackage>());
        }
    }
}
