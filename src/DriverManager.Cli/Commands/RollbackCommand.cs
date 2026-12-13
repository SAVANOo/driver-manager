using DriverManager.Core.Installation;

namespace DriverManager.Cli.Commands;

internal static class RollbackCommand
{
    public static async Task<int> RunAsync(string[] args, DriverUpdateOrchestrator orchestrator)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--dry-run"], []);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine(parsed.Error);
            return 1;
        }

        if (parsed.ShowHelp || parsed.Positionals.Count == 0)
        {
            PrintHelp();
            return 0;
        }

        if (!long.TryParse(parsed.GetPositional(0), out long historyId) || historyId <= 0)
        {
            Console.Error.WriteLine("Erro: informe um ID numérico válido do histórico (veja com 'driver-manager history').");
            return 1;
        }

        bool dryRun = parsed.HasFlag("--dry-run");
        OrchestrationResult result = await orchestrator.RollbackAsync(historyId, dryRun: dryRun);

        Console.WriteLine(result.Message);
        if (result.RebootRequired)
        {
            Console.WriteLine("Atenção: reinicialização recomendada para concluir o rollback.");
        }

        return result.Succeeded ? 0 : 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager rollback <history-id> [opções]

            Opções:
              --dry-run    Simula o rollback sem exigir Admin nem alterar o sistema
              -h, --help   Exibe esta ajuda
            """);
    }
}
