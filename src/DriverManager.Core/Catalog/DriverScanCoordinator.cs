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
/// Coordinates parallel hardware scanning and catalog provider queries with live progress reporting.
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
        CancellationToken cancellationToken = default)
    {
        progress?.Report(new ScanProgress("Enumerando barramento PnP e drivers instalados...", 15, 0, 0));

        Task<IReadOnlyList<DeviceInventoryItem>> inventoryTask = _scanner.ScanAsync(cancellationToken);
        Task<IReadOnlyList<IgnoredUpdate>> ignoredTask = _repository.GetIgnoredAsync(cancellationToken);
        await Task.WhenAll(inventoryTask, ignoredTask);

        IReadOnlyList<DeviceInventoryItem> inventory = inventoryTask.Result;
        var ignoredKeys = ignoredTask.Result
            .Select(static i => i.TargetKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        progress?.Report(new ScanProgress(
            "Consultando fontes de atualização e componentes de jogos...",
            55,
            inventory.Count,
            inventory.Count));

        IReadOnlyList<DriverPackage>[] providerResults = await Task.WhenAll(
            providers.Select(p => SafeSearchAsync(p, inventory, cancellationToken)));

        var allPackages = new List<DriverPackage>();
        foreach (IReadOnlyList<DriverPackage> list in providerResults)
        {
            allPackages.AddRange(list);
        }

        progress?.Report(new ScanProgress(
            "Classificando compatibilidade e prioridade...",
            88,
            inventory.Count,
            inventory.Count));

        IReadOnlyList<DriverCandidate> candidates = _rankingEngine.Evaluate(
            inventory,
            allPackages,
            ignoredKeys,
            policy);

        progress?.Report(new ScanProgress(
            $"Verificação concluída ({candidates.Count} pendência(s)).",
            100,
            inventory.Count,
            inventory.Count));

        return new ScanCoordinatorResult(inventory, candidates);
    }

    private static async Task<IReadOnlyList<DriverPackage>> SafeSearchAsync(
        IDriverCatalogProvider provider,
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken)
    {
        try
        {
            return await provider.SearchAsync(inventory, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Array.Empty<DriverPackage>();
        }
    }
}
