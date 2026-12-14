using DriverManager.Core.Privacy;
using DriverManager.Core.Results;

namespace DriverManager.Cli.Commands;

internal static class PrivacyCommand
{
    public static async Task<int> RunAsync(string[] args, IPrivacyService privacyService)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            PrintHelp();
            return 0;
        }

        string action = args[0].ToLowerInvariant();
        string[] rest = args[1..];

        return action switch
        {
            "export" => await ExportAsync(rest, privacyService),
            "import" => await ImportAsync(rest, privacyService),
            "erase" => await EraseAsync(rest, privacyService),
            _ => InvalidAction(args[0])
        };
    }

    private static async Task<int> ExportAsync(string[] args, IPrivacyService privacyService)
    {
        ParsedArgs parsed = ArgParser.Parse(args, [], ["--out", "--output"]);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine($"Erro: {parsed.Error}");
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        string? outputPath = parsed.GetValue("--out") ?? parsed.GetValue("--output");
        try
        {
            string path = await privacyService.ExportAsync(outputPath);
            Console.WriteLine($"Dados pessoais exportados para: {path}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Erro ao exportar dados: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> ImportAsync(string[] args, IPrivacyService privacyService)
    {
        ParsedArgs parsed = ArgParser.Parse(args, [], ["--in", "--input"]);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine($"Erro: {parsed.Error}");
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        string? inputPath = parsed.GetValue("--in") ?? parsed.GetValue("--input");
        if (string.IsNullOrWhiteSpace(inputPath))
        {
            Console.Error.WriteLine("Erro: informe o arquivo com --in <arquivo>.");
            return 1;
        }

        try
        {
            StateImportResult result = await privacyService.ImportAsync(inputPath);
            Console.WriteLine(
                $"Estado importado: {result.HistoryImported} histórico(s), " +
                $"{result.IgnoredImported} ignorado(s), {result.BackupsImported} backup(s).");
            return 0;
        }
        catch (Exception ex) when (ex is OperationException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Erro ao importar estado: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> EraseAsync(string[] args, IPrivacyService privacyService)
    {
        ParsedArgs parsed = ArgParser.Parse(args, ["--include-backups"], []);
        if (!parsed.Succeeded)
        {
            Console.Error.WriteLine($"Erro: {parsed.Error}");
            return 1;
        }

        if (parsed.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        bool includeBackups = parsed.HasFlag("--include-backups");
        PrivacyEraseResult result = await privacyService.EraseAsync(includeBackups);

        Console.WriteLine(
            $"Dados apagados: {result.DatabaseFilesRemoved} arquivo(s) de banco, " +
            $"{result.LogFilesRemoved} log(s), {result.BackupDirectoriesRemoved} pasta(s) de backup.");

        if (!result.Succeeded)
        {
            foreach (string error in result.Errors)
            {
                Console.Error.WriteLine($"Falha ao remover: {error}");
            }

            return 1;
        }

        return 0;
    }

    private static int InvalidAction(string action)
    {
        Console.Error.WriteLine($"Subcomando inválido para 'privacy': '{action}'.");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager privacy <subcomando>

            Subcomandos:
              export [--out <arquivo>]        Exporta histórico, ignorados e backups em JSON
              import --in <arquivo>           Importa estado de um JSON exportado (versão validada)
              erase [--include-backups]       Apaga banco, cache, ignorados, histórico e logs
                                              (pastas de backup só são removidas com --include-backups)
            """);
    }
}
