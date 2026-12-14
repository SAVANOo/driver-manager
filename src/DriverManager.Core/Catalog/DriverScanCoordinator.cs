using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using System.Diagnostics;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Represents the scan progress record.
/// </summary>
/// <param name="Stage">The stage value.</param>
/// <param name="Percentage">The percentage value.</param>
/// <param name="DevicesScanned">The devices scanned value.</param>
/// <param name="TotalDevices">The total devices value.</param>
/// <summary>
/// Represents the scan progress record.
/// </summary>
public sealed record ScanProgress(
    string Stage,
    int Percentage,
    int DevicesScanned,
    int TotalDevices);

/// <summary>
/// Represents the scan coordinator result record.
/// </summary>
/// <param name="Inventory">The inventory value.</param>
/// <param name="Candidates">The candidates value.</param>
/// <param name="Timings">The timings value.</param>
/// <summary>
/// Represents the scan coordinator result record.
/// </summary>
public sealed record ScanCoordinatorResult(
    IReadOnlyList<DeviceInventoryItem> Inventory,
    IReadOnlyList<DriverCandidate> Candidates,
    ScanTimings? Timings = null);

/// <summary>
/// Coordinates parallel hardware scanning and incremental catalog provider queries with live progress reporting.
/// </summary>
public sealed class DriverScanCoordinator
{
    private readonly IHardwareScanner _scanner;
    private readonly IStateRepository _repository;
    private readonly IVersionRankingEngine _rankingEngine;
    private readonly IAppLogger _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DriverScanCoordinator"/>.
    /// </summary>
    public DriverScanCoordinator(
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine,
        IAppLogger? logger = null)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _rankingEngine = rankingEngine ?? throw new ArgumentNullException(nameof(rankingEngine));
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    /// <summary>
    /// Executes the scan operation asynchronously.
    /// </summary>
    public async Task<ScanCoordinatorResult> ScanAsync(
        IReadOnlyList<IDriverCatalogProvider> providers,
        RankingPolicy policy,
        IProgress<ScanProgress>? progress = null,
        Action<ScanCoordinatorResult>? onPartialResult = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report(new ScanProgress("Enumerando barramento PnP e drivers instalados...", 12, 0, 0));

        var timings = new ScanTimingsCollector();
        Stopwatch hardwareTimer = Stopwatch.StartNew();
        Task<IReadOnlyList<DeviceInventoryItem>> inventoryTask = MeasureHardwareAsync();
        // Microsoft.Data.Sqlite conclui chamadas "async" de forma síncrona; isola o I/O do thread da UI.
        Task<IReadOnlyList<IgnoredUpdate>> ignoredTask = Task.Run(
            () => _repository.GetIgnoredAsync(cancellationToken),
            cancellationToken);
        await Task.WhenAll(inventoryTask, ignoredTask);
        timings.RecordHardware(hardwareTimer.Elapsed);

        async Task<IReadOnlyList<DeviceInventoryItem>> MeasureHardwareAsync()
        {
            IReadOnlyList<DeviceInventoryItem> items = await _scanner.ScanAsync(cancellationToken);
            hardwareTimer.Stop();
            return items;
        }

        IReadOnlyList<DeviceInventoryItem> inventory = inventoryTask.Result;
        var ignoredKeys = ignoredTask.Result
            .Select(static i => i.TargetKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        onPartialResult?.Invoke(new ScanCoordinatorResult(inventory, Array.Empty<DriverCandidate>()));

        if (providers.Count == 0)
        {
            progress?.Report(new ScanProgress("Verificação concluída.", 100, inventory.Count, inventory.Count));
            ScanTimings emptyTimings = timings.Build();
            LogTimings("scan.complete", emptyTimings, inventory.Count, 0, 0);
            return new ScanCoordinatorResult(inventory, Array.Empty<DriverCandidate>(), emptyTimings);
        }

        progress?.Report(new ScanProgress(
            $"Inventário concluído ({inventory.Count} dispositivos). Consultando fontes...",
            35,
            inventory.Count,
            inventory.Count));

        // Cada provedor pode fazer trabalho síncrono antes do primeiro await (Process.Start, cache SQLite);
        // iniciar em Task.Run garante que o scan nunca bloqueie o thread da UI.
        var pendingTasks = providers
            .Select(p => Task.Run(() => NamedSearchAsync(p, inventory, cancellationToken), cancellationToken))
            .ToList();

        var allPackages = new List<DriverPackage>();
        int completedCount = 0;
        int totalProviders = providers.Count;
        IReadOnlyList<DriverCandidate> latestCandidates = Array.Empty<DriverCandidate>();

        while (pendingTasks.Count > 0)
        {
            Task<(ProviderSource Source, IReadOnlyList<DriverPackage> Packages, Exception? Error, TimeSpan Duration)> finished = await Task.WhenAny(pendingTasks);
            pendingTasks.Remove(finished);

            (ProviderSource source, IReadOnlyList<DriverPackage> found, Exception? error, TimeSpan duration) = await finished;
            allPackages.AddRange(found);
            completedCount++;
            timings.RecordProvider(source, duration, error is null);

            if (error is not null)
            {
                _logger.Log(
                    LogLevel.Warning,
                    "scan.provider",
                    $"Provedor {FormatSourceLabel(source)} falhou e foi ignorado.",
                    new Dictionary<string, object?> { ["provider"] = source.ToString() },
                    error);
            }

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

        ScanTimings finalTimings = timings.Build();
        LogTimings("scan.complete", finalTimings, inventory.Count, latestCandidates.Count, totalProviders);

        return new ScanCoordinatorResult(inventory, latestCandidates, finalTimings);
    }

    private void LogTimings(
        string operation,
        ScanTimings timings,
        int devices,
        int candidates,
        int providers)
    {
        var fields = new Dictionary<string, object?>
        {
            ["durationMs"] = timings.TotalMs,
            ["devices"] = devices,
            ["candidates"] = candidates,
            ["providers"] = providers
        };

        foreach (KeyValuePair<string, object?> field in timings.ToLogFields())
        {
            fields[field.Key] = field.Value;
        }

        _logger.Log(
            LogLevel.Information,
            operation,
            "Verificação de drivers concluída. " + timings.FormatInline(),
            fields);
    }

    private static string FormatSourceLabel(ProviderSource source) => source switch
    {
        ProviderSource.WindowsUpdate => "Windows Update",
        ProviderSource.MicrosoftUpdateCatalog => "Microsoft Update Catalog",
        ProviderSource.GameRuntime => "Componentes de Jogos (Winget)",
        _ => source.ToString()
    };

    private static async Task<(ProviderSource Source, IReadOnlyList<DriverPackage> Packages, Exception? Error, TimeSpan Duration)> NamedSearchAsync(
        IDriverCatalogProvider provider,
        IReadOnlyList<DeviceInventoryItem> inventory,
        CancellationToken cancellationToken)
    {
        Stopwatch timer = Stopwatch.StartNew();
        try
        {
            IReadOnlyList<DriverPackage> result = await provider.SearchAsync(inventory, cancellationToken);
            timer.Stop();
            return (provider.Source, result, null, timer.Elapsed);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            timer.Stop();
            return (provider.Source, Array.Empty<DriverPackage>(), ex, timer.Elapsed);
        }
    }
}
