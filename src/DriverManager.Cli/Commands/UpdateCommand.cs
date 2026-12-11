using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;

namespace DriverManager.Cli.Commands;

internal static class UpdateCommand
{
    public static async Task<int> RunAsync(
        string[] args,
        IHardwareScanner scanner,
        IStateRepository repository,
        IVersionRankingEngine rankingEngine,
        DriverUpdateOrchestrator orchestrator,
        IPrivilegeChecker privilegeChecker)
    {
        if (!TryParseOptions(args, out UpdateOptions options, out string? error))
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

        if (!options.All && string.IsNullOrWhiteSpace(options.DeviceFilter))
        {
            Console.Error.WriteLine("Erro: informe '--all' ou '--device <termo>'.");
            PrintHelp();
            return 1;
        }

        if (!options.DryRun && !privilegeChecker.IsAdministrator())
        {
            Console.Error.WriteLine("Erro: o comando 'update' exige privilégios de Administrador (execute como Administrador ou use --dry-run).");
            return 1;
        }

        var scanOptions = new ScanCommand.ScanOptions(
            IncludeGames: options.IncludeGames,
            Online: options.Online,
            IncludeCatalog: options.IncludeCatalog,
            Policy: options.Policy);

        IReadOnlyList<DriverCandidate> candidates = await ScanCommand.ExecuteScanAsync(
            scanOptions,
            scanner,
            repository,
            rankingEngine);

        // Pick top candidate per device/package
        List<DriverCandidate> selected = candidates
            .GroupBy(static c => c.InventoryItem?.Device.DeviceId ?? c.Package.PackageId, StringComparer.OrdinalIgnoreCase)
            .Select(static g => g.First())
            .Where(c => options.All || MatchesDevice(c, options.DeviceFilter!))
            .ToList();

        if (selected.Count == 0)
        {
            Console.WriteLine("Nenhuma atualização pendente encontrada para os critérios informados.");
            return 0;
        }

        bool anyFailure = false;
        bool rebootRequired = false;

        foreach (DriverCandidate candidate in selected)
        {
            OrchestrationResult result = await orchestrator.ApplyCandidateAsync(
                candidate,
                dryRun: options.DryRun,
                createRestorePoint: !options.NoRestorePoint);

            Console.WriteLine(result.Message);
            if (!result.Succeeded)
            {
                anyFailure = true;
            }

            if (result.RebootRequired)
            {
                rebootRequired = true;
            }
        }

        if (rebootRequired)
        {
            Console.WriteLine("Atenção: uma reinicialização do Windows é necessária para concluir a atualização.");
        }

        return anyFailure ? 1 : 0;
    }

    private static bool MatchesDevice(DriverCandidate candidate, string filter)
    {
        if (candidate.InventoryItem is { } item)
        {
            return item.Device.DeviceId.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || item.Device.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(item.Device.DeviceClass) &&
                    item.Device.DeviceClass.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        return candidate.Package.Title.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || candidate.Package.PackageId.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseOptions(string[] args, out UpdateOptions options, out string? error)
    {
        options = new UpdateOptions();
        error = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    options = options with { ShowHelp = true };
                    return true;
                case "--all":
                    options = options with { All = true };
                    break;
                case "--dry-run":
                    options = options with { DryRun = true };
                    break;
                case "--no-restore-point":
                    options = options with { NoRestorePoint = true };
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
                case "--device":
                    if (i + 1 >= args.Length)
                    {
                        error = "A opção '--device' exige um filtro.";
                        return false;
                    }
                    options = options with { DeviceFilter = args[++i] };
                    break;
                case "--policy":
                    if (i + 1 >= args.Length)
                    {
                        error = "A opção '--policy' exige 'stability' ou 'latest'.";
                        return false;
                    }
                    string rawPolicy = args[++i].ToLowerInvariant();
                    options = rawPolicy switch
                    {
                        "stability" or "stabilityfirst" => options with { Policy = RankingPolicy.StabilityFirst },
                        "latest" or "latestfirst" => options with { Policy = RankingPolicy.LatestFirst },
                        _ => options
                    };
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
            Uso: driver-manager update [opções]

            Opções:
              --all                       Atualiza todos os itens elegíveis encontrados no scan
              --device <filtro>           Atualiza apenas o dispositivo correspondente
              --policy <stability|latest> Política de seleção (padrão: stability)
              --include-games             Inclui runtimes de jogos
              --online                    Consulta Windows Update online
              --include-catalog           Consulta também Microsoft Update Catalog
              --no-restore-point          Não cria Ponto de Restauração antes de instalar
              --dry-run                   Simula o plano completo sem alterar o sistema
              -h, --help                  Exibe esta ajuda
            """);
    }

    private sealed record UpdateOptions(
        bool ShowHelp = false,
        bool All = false,
        bool DryRun = false,
        bool NoRestorePoint = false,
        bool IncludeGames = false,
        bool Online = false,
        bool IncludeCatalog = false,
        string? DeviceFilter = null,
        RankingPolicy Policy = RankingPolicy.StabilityFirst);
}
