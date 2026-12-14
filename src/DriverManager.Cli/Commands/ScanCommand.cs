using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;

namespace DriverManager.Cli.Commands;

internal static class ScanCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<int> RunAsync(
        string[] args,
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine)
    {
        if (!TryParseOptions(args, out ScanOptions options, out string? error))
        {
            Console.Error.WriteLine($"Erro: {error}");
            PrintHelp();
            return 1;
        }

        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        ScanExecutionResult execution = await ExecuteScanWithTimingsAsync(
            options,
            scanner,
            repository,
            rankingEngine);

        if (options.AsJson)
        {
            Console.WriteLine(JsonSerializer.Serialize(execution.Candidates, JsonOptions));
            if (options.ShowTimings)
            {
                Console.Error.WriteLine(execution.Timings.FormatInline());
            }
            return 0;
        }

        PrintSummaryAndTable(execution.Candidates, options.Policy);
        if (options.ShowTimings)
        {
            Console.WriteLine();
            Console.WriteLine(execution.Timings.FormatInline());
        }
        return 0;
    }

    internal static async Task<IReadOnlyList<DriverCandidate>> ExecuteScanAsync(
        ScanOptions options,
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine,
        CancellationToken cancellationToken = default)
    {
        ScanExecutionResult execution = await ExecuteScanWithTimingsAsync(
            options,
            scanner,
            repository,
            rankingEngine,
            cancellationToken);
        return execution.Candidates;
    }

    internal static async Task<ScanExecutionResult> ExecuteScanWithTimingsAsync(
        ScanOptions options,
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine,
        CancellationToken cancellationToken = default)
    {
        var timings = new ScanTimingsCollector();

        Stopwatch hardwareTimer = Stopwatch.StartNew();
        IReadOnlyList<DeviceInventoryItem> inventory = await scanner.ScanAsync(cancellationToken);
        hardwareTimer.Stop();
        timings.RecordHardware(hardwareTimer.Elapsed);

        IReadOnlyList<IgnoredUpdate> ignoredList = await repository.GetIgnoredAsync(cancellationToken);
        var ignoredKeys = ignoredList
            .Select(static i => i.TargetKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(15)
        };
        IReadOnlyList<IDriverCatalogProvider> providers = ScanProviderFactory.Create(
            new ScanSourceOptions(options.Online, options.IncludeCatalog, options.IncludeGames),
            httpClient,
            repository);

        var allPackages = new List<DriverPackage>();
        foreach (IDriverCatalogProvider provider in providers)
        {
            Stopwatch providerTimer = Stopwatch.StartNew();
            bool succeeded = true;
            try
            {
                IReadOnlyList<DriverPackage> found = await provider.SearchAsync(inventory, cancellationToken);
                allPackages.AddRange(found);
            }
            catch (Exception)
            {
                succeeded = false;
                throw;
            }
            finally
            {
                providerTimer.Stop();
                timings.RecordProvider(provider.Source, providerTimer.Elapsed, succeeded);
            }
        }

        IReadOnlyList<DriverCandidate> candidates = rankingEngine.Evaluate(inventory, allPackages, ignoredKeys, options.Policy);
        ScanTimings finalTimings = timings.Build();

        var fields = new Dictionary<string, object?>
        {
            ["devices"] = inventory.Count,
            ["candidates"] = candidates.Count,
            ["providers"] = providers.Count
        };
        foreach (KeyValuePair<string, object?> field in finalTimings.ToLogFields())
        {
            fields[field.Key] = field.Value;
        }

        AppLog.Info("scan.complete", "Verificação de drivers concluída. " + finalTimings.FormatInline(), fields);

        return new ScanExecutionResult(candidates, finalTimings);
    }

    private static void PrintSummaryAndTable(
        IReadOnlyList<DriverCandidate> candidates,
        RankingPolicy policy)
    {
        int outdated = candidates.Count(static c => c.Classification == UpdateClassification.Outdated);
        int missing = candidates.Count(static c => c.Classification == UpdateClassification.Missing);
        int faulty = candidates.Count(static c => c.Classification == UpdateClassification.Faulty);
        int games = candidates.Count(static c => c.Classification == UpdateClassification.GameRuntime);

        Console.WriteLine(
            $"Scan ({policy}): {candidates.Count} pendência(s) | Desatualizados: {outdated} | Ausentes: {missing} | Com erro: {faulty} | Game Runtimes: {games}");
        Console.WriteLine();

        if (candidates.Count == 0)
        {
            Console.WriteLine("Nenhuma atualização ou pendência encontrada.");
            return;
        }

        string header =
            $"{"Classif.",-12} {"Fonte",-22} {"Dispositivo / Runtime",-34} {"Atual",-14} {"Disponível",-20} {"WHQL",-5} {"Package ID"}";
        Console.WriteLine(header);
        Console.WriteLine(new string('-', header.Length + 12));

        foreach (DriverCandidate c in candidates)
        {
            string targetName = c.InventoryItem?.Device.Name ?? c.Package.Title;
            string currentVer = c.InventoryItem?.InstalledDriver?.DriverVersion ?? "-";
            string nextVer = c.Package.Version ?? "-";
            string whql = c.Package.IsWhql ? "Sim" : "Não";

            Console.WriteLine(
                $"{c.Classification,-12} {c.Package.Source,-22} {Truncate(targetName, 34),-34} {Truncate(currentVer, 14),-14} {Truncate(nextVer, 20),-20} {whql,-5} {c.Package.PackageId}");
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : string.Concat(value.AsSpan(0, maxLength - 1), "…");

    private static bool TryParseOptions(string[] args, out ScanOptions options, out string? error)
    {
        ParsedArgs parsed = ArgParser.Parse(
            args,
            ["--json", "--include-games", "--online", "--include-catalog", "--timings"],
            ["--policy"]);

        error = parsed.Error;
        options = new ScanOptions
        {
            ShowHelp = parsed.ShowHelp,
            AsJson = parsed.HasFlag("--json"),
            IncludeGames = parsed.HasFlag("--include-games"),
            Online = parsed.HasFlag("--online"),
            IncludeCatalog = parsed.HasFlag("--include-catalog"),
            ShowTimings = parsed.HasFlag("--timings")
        };

        if (!parsed.Succeeded)
        {
            return false;
        }

        string? rawPolicy = parsed.GetValue("--policy");
        if (rawPolicy is not null)
        {
            switch (rawPolicy.ToLowerInvariant())
            {
                case "stability" or "stabilityfirst":
                    options = options with { Policy = RankingPolicy.StabilityFirst };
                    break;
                case "latest" or "latestfirst":
                    options = options with { Policy = RankingPolicy.LatestFirst };
                    break;
                default:
                    error = $"Política inválida: '{rawPolicy}'. Use 'stability' ou 'latest'.";
                    return false;
            }
        }

        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager scan [opções]

            Opções:
              --policy <stability|latest>  Estratégia de ranking (padrão: stability)
              --include-games              Inclui verificação de runtimes de jogos via Winget
              --online                     Consulta Windows Update online (mais lento)
              --include-catalog            Consulta também Microsoft Update Catalog por Hardware ID
              --json                       Exibe a saída em formato JSON
              --timings                    Exibe timings (hardware, provedores e total)
              -h, --help                   Exibe esta ajuda
            """);
    }

    internal sealed record ScanOptions(
        bool ShowHelp = false,
        bool AsJson = false,
        bool IncludeGames = false,
        bool Online = false,
        bool IncludeCatalog = false,
        RankingPolicy Policy = RankingPolicy.StabilityFirst,
        bool ShowTimings = false);

    internal sealed record ScanExecutionResult(
        IReadOnlyList<DriverCandidate> Candidates,
        ScanTimings Timings);
}
