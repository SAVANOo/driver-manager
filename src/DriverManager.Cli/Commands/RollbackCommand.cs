using DriverManager.Core.Installation;

namespace DriverManager.Cli.Commands;

internal static class RollbackCommand
{
    public static async Task<int> RunAsync(string[] args, DriverUpdateOrchestrator orchestrator)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintHelp();
            return 0;
        }

        if (!long.TryParse(args[0], out long historyId) || historyId <= 0)
        {
            Console.Error.WriteLine("Erro: informe um ID numérico válido do histórico (veja com 'driver-manager history').");
            return 1;
        }

        bool dryRun = args.Skip(1).Contains("--dry-run");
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
