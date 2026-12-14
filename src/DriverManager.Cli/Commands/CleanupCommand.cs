using DriverManager.Core.Retention;

namespace DriverManager.Cli.Commands;

internal static class CleanupCommand
{
    public static async Task<int> RunAsync(
        string[] args,
        IRetentionCleanupService cleanupService,
        RetentionPolicy defaults)
    {
        ArgumentNullException.ThrowIfNull(cleanupService);
        ArgumentNullException.ThrowIfNull(defaults);

        ParsedArgs parsed = ArgParser.Parse(
            args,
            [],
            ["--cache-days", "--download-days", "--max-backups"]);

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

        if (parsed.Positionals.Count > 0)
        {
            Console.Error.WriteLine($"Erro: argumento inesperado '{parsed.Positionals[0]}'.");
            PrintHelp();
            return 1;
        }

        if (!TryResolveOverride(parsed, "--cache-days", defaults.CacheRetentionDays, out int cacheDays) ||
            !TryResolveOverride(parsed, "--download-days", defaults.TemporaryDownloadRetentionDays, out int downloadDays) ||
            !TryResolveOverride(parsed, "--max-backups", defaults.MaxBackups, out int maxBackups))
        {
            return 1;
        }

        var policy = new RetentionPolicy(cacheDays, downloadDays, maxBackups).Normalize();
        RetentionCleanupResult result = await cleanupService.CleanupAsync(policy);

        Console.WriteLine(
            $"Limpeza concluída: {result.ExpiredCacheEntriesRemoved} cache(s), " +
            $"{result.ExpiredBackupsRemoved} backup(s) e {result.TemporaryDownloadEntriesRemoved} download(s) temporário(s) removido(s).");

        if (result.PreservedRollbackBackupIds.Count > 0)
        {
            Console.WriteLine(
                $"Backups preservados por rollback disponível: {result.PreservedRollbackBackupIds.Count}.");
        }

        if (result.RemovedCacheKeys.Count > 0)
        {
            Console.WriteLine($"Chaves de cache removidas: {string.Join(", ", result.RemovedCacheKeys)}");
        }

        if (result.RemovedBackupIds.Count > 0)
        {
            Console.WriteLine($"IDs de backup removidos: {string.Join(", ", result.RemovedBackupIds)}");
        }

        if (result.RemovedTemporaryEntries.Count > 0)
        {
            Console.WriteLine($"Downloads removidos: {string.Join(", ", result.RemovedTemporaryEntries)}");
        }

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

    private static bool TryResolveOverride(
        ParsedArgs parsed,
        string option,
        int defaultValue,
        out int value)
    {
        string? raw = parsed.GetValue(option);
        if (raw is null)
        {
            value = defaultValue;
            return true;
        }

        if (int.TryParse(raw, out int parsedValue) && parsedValue > 0)
        {
            value = parsedValue;
            return true;
        }

        Console.Error.WriteLine($"Erro: '{option}' exige um inteiro positivo.");
        value = defaultValue;
        return false;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager cleanup [opções]

            Remove cache expirado, downloads temporários antigos e backups além do limite,
            preservando sempre backups com rollback disponível.

            Opções (usam settings.json quando omitidas):
              --cache-days <dias>      Retenção de cache do catálogo
              --download-days <dias>   Retenção de downloads temporários
              --max-backups <itens>    Máximo de backups mantidos
            """);
    }
}
