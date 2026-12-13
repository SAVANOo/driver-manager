using DriverManager.Core.Installation;

namespace DriverManager.Cli.Commands;

internal static class InstallCommand
{
    public static async Task<int> RunAsync(string[] args, DriverUpdateOrchestrator orchestrator)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--dry-run", "--no-restore-point"], []);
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

        string path = parsed.GetPositional(0)!;
        bool dryRun = parsed.HasFlag("--dry-run");
        bool noRestorePoint = parsed.HasFlag("--no-restore-point");

        OrchestrationResult result = await orchestrator.InstallLocalPackageAsync(
            path,
            dryRun: dryRun,
            createRestorePoint: !noRestorePoint);

        Console.WriteLine(result.Message);
        if (result.RebootRequired)
        {
            Console.WriteLine("Atenção: reinicialização recomendada para concluir a instalação.");
        }

        return result.Succeeded ? 0 : 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager install <caminho-pacote-ou-inf> [opções]

            Opções:
              --no-restore-point    Não cria Ponto de Restauração antes da instalação
              --dry-run             Simula a instalação sem exigir Admin nem alterar o sistema
              -h, --help            Exibe esta ajuda
            """);
    }
}
