using DriverManager.Core.Installation;

namespace DriverManager.Cli.Commands;

internal static class InstallCommand
{
    public static async Task<int> RunAsync(string[] args, DriverUpdateOrchestrator orchestrator)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintHelp();
            return 0;
        }

        string? path = null;
        bool dryRun = false;
        bool noRestorePoint = false;

        foreach (string arg in args)
        {
            switch (arg)
            {
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--no-restore-point":
                    noRestorePoint = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        Console.Error.WriteLine($"Opção desconhecida: '{arg}'.");
                        return 1;
                    }
                    path ??= arg;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            Console.Error.WriteLine("Erro: informe o caminho para o pacote (.inf, .cab ou .zip).");
            return 1;
        }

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
