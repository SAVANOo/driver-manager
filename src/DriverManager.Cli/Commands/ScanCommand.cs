using System.Text.Json;
using System.Text.Json.Serialization;
using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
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

        IReadOnlyList<DriverCandidate> candidates = await ExecuteScanAsync(
            options,
            scanner,
            repository,
            rankingEngine);

        if (options.AsJson)
        {
            Console.WriteLine(JsonSerializer.Serialize(candidates, JsonOptions));
            return 0;
        }

        PrintSummaryAndTable(candidates, options.Policy);
        return 0;
    }

    internal static async Task<IReadOnlyList<DriverCandidate>> ExecuteScanAsync(
        ScanOptions options,
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DeviceInventoryItem> inventory = await scanner.ScanAsync(cancellationToken);
        IReadOnlyList<IgnoredUpdate> ignoredList = await repository.GetIgnoredAsync(cancellationToken);
        var ignoredKeys = ignoredList
            .Select(static i => i.TargetKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var providers = new List<IDriverCatalogProvider>
        {
            new WuaCatalogProvider(online: options.Online)
        };

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        if (options.IncludeCatalog)
        {
            providers.Add(new MicrosoftUpdateCatalogProvider(httpClient, repository));
        }

        if (options.IncludeGames)
        {
            providers.Add(new WingetGameRuntimeProvider());
        }

        var allPackages = new List<DriverPackage>();
        foreach (IDriverCatalogProvider provider in providers)
        {
            IReadOnlyList<DriverPackage> found = await provider.SearchAsync(inventory, cancellationToken);
            allPackages.AddRange(found);
        }

        return rankingEngine.Evaluate(inventory, allPackages, ignoredKeys, options.Policy);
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
        options = new ScanOptions();
        error = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    options = options with { ShowHelp = true };
                    return true;
                case "--json":
                    options = options with { AsJson = true };
                    break;
                case "--include-games":
                    options = options with { IncludeGames = true };
                    break;
                case "--online":
                    options = options with { Online = true };
                    break;
                case "--include-catalog":
                    options = options with { IncludeCatalog = true };
                    break;
                case "--policy":
                    if (i + 1 >= args.Length)
                    {
                        error = "A opção '--policy' exige 'stability' ou 'latest'.";
                        return false;
                    }
                    string rawPolicy = args[++i].ToLowerInvariant();
                    if (rawPolicy is "stability" or "stabilityfirst")
                    {
                        options = options with { Policy = RankingPolicy.StabilityFirst };
                    }
                    else if (rawPolicy is "latest" or "latestfirst")
                    {
                        options = options with { Policy = RankingPolicy.LatestFirst };
                    }
                    else
                    {
                        error = $"Política inválida: '{rawPolicy}'. Use 'stability' ou 'latest'.";
                        return false;
                    }
                    break;
                default:
                    error = $"Opção desconhecida: '{args[i]}'.";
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
              -h, --help                   Exibe esta ajuda
            """);
    }

    internal sealed record ScanOptions(
        bool ShowHelp = false,
        bool AsJson = false,
        bool IncludeGames = false,
        bool Online = false,
        bool IncludeCatalog = false,
        RankingPolicy Policy = RankingPolicy.StabilityFirst);
}
