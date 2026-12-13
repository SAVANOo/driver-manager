using DriverManager.Core.Backup;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Security;

namespace DriverManager.Cli.Commands;

internal static class BackupCommand
{
    public static async Task<int> RunAsync(
        string[] args,
        IHardwareScanner scanner,
        IBackupService backupService,
        IPrivilegeChecker privilegeChecker)
    {
        if (!TryParseOptions(args, out BackupOptions options, out string? error))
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
            Console.Error.WriteLine("Erro: informe '--device <termo>' ou '--all'.");
            PrintHelp();
            return 1;
        }

        if (!options.DryRun && !privilegeChecker.IsAdministrator())
        {
            Console.Error.WriteLine("Erro: o comando 'backup' exige privilégios de Administrador (execute como Administrador ou use --dry-run).");
            return 1;
        }

        if (options.All)
        {
            if (options.DryRun)
            {
                string target = options.OutputDir ?? Path.Combine(PnpUtilBackupService.GetDefaultBackupsRoot(), "<timestamp>_all-drivers");
                Console.WriteLine($"[DRY-RUN] Criaria Ponto de Restauração: {!options.NoRestorePoint}");
                Console.WriteLine($"[DRY-RUN] Executaria: pnputil.exe /export-driver * \"{target}\"");
                return 0;
            }

            BackupExecutionResult allResult = await backupService.BackupAllAsync(
                options.OutputDir,
                createRestorePoint: !options.NoRestorePoint);

            if (allResult.RestorePointResult is not null)
            {
                Console.WriteLine($"Ponto de restauração: {allResult.RestorePointResult.Message}");
            }

            Console.WriteLine(allResult.Message);
            return allResult.Succeeded ? 0 : 1;
        }

        IReadOnlyList<DeviceInventoryItem> inventory = await scanner.ScanAsync();
        List<DeviceInventoryItem> matches = inventory
            .Where(item =>
                item.InstalledDriver is not null &&
                !string.IsNullOrWhiteSpace(item.InstalledDriver.InfName) &&
                (item.Device.DeviceId.Contains(options.DeviceFilter!, StringComparison.OrdinalIgnoreCase) ||
                 item.Device.Name.Contains(options.DeviceFilter!, StringComparison.OrdinalIgnoreCase) ||
                 (!string.IsNullOrWhiteSpace(item.Device.DeviceClass) &&
                  item.Device.DeviceClass.Contains(options.DeviceFilter!, StringComparison.OrdinalIgnoreCase))))
            .ToList();

        if (matches.Count == 0)
        {
            Console.WriteLine($"Nenhum dispositivo com driver .inf encontrado para '{options.DeviceFilter}'.");
            return 1;
        }

        if (options.DryRun)
        {
            Console.WriteLine($"[DRY-RUN] {matches.Count} dispositivo(s) selecionado(s) para backup:");
            Console.WriteLine($"[DRY-RUN] Ponto de Restauração: {!options.NoRestorePoint}");
            foreach (DeviceInventoryItem item in matches)
            {
                Console.WriteLine($"  - {item.Device.Name} ({item.InstalledDriver!.InfName}) -> pnputil /export-driver {item.InstalledDriver.InfName}");
            }
            return 0;
        }

        bool anyFailure = false;
        bool createRp = !options.NoRestorePoint;
        foreach (DeviceInventoryItem item in matches)
        {
            BackupExecutionResult result = await backupService.BackupDeviceAsync(
                item,
                options.OutputDir,
                createRestorePoint: createRp);
            createRp = false; // Create restore point at most once per batch.

            if (result.RestorePointResult is not null)
            {
                Console.WriteLine($"Ponto de restauração: {result.RestorePointResult.Message}");
            }

            Console.WriteLine(result.Message);
            if (!result.Succeeded)
            {
                anyFailure = true;
            }
        }

        return anyFailure ? 1 : 0;
    }

    private static bool TryParseOptions(string[] args, out BackupOptions options, out string? error)
    {
        ParsedArgs parsed = ArgParser.Parse(
            args,
            ["--all", "--dry-run", "--no-restore-point"],
            ["--device", "--out"]);

        error = parsed.Error;
        options = new BackupOptions
        {
            ShowHelp = parsed.ShowHelp,
            All = parsed.HasFlag("--all"),
            DryRun = parsed.HasFlag("--dry-run"),
            NoRestorePoint = parsed.HasFlag("--no-restore-point"),
            DeviceFilter = parsed.GetValue("--device"),
            OutputDir = parsed.GetValue("--out")
        };
        return parsed.Succeeded;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Uso: driver-manager backup [opções]

            Opções:
              --device <filtro>     Exporta drivers que correspondem ao nome, classe ou DeviceId
              --all                 Exporta todos os drivers de terceiros instalados
              --out <diretório>     Diretório de destino para o backup
              --no-restore-point    Não cria Ponto de Restauração antes do backup
              --dry-run             Simula o plano de backup sem exigir Admin nem alterar o sistema
              -h, --help            Exibe esta ajuda
            """);
    }

    private sealed record BackupOptions(
        bool ShowHelp = false,
        bool All = false,
        bool DryRun = false,
        bool NoRestorePoint = false,
        string? DeviceFilter = null,
        string? OutputDir = null);
}
