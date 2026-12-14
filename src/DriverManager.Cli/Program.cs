using System.Text;
using DriverManager.Cli.Commands;
using DriverManager.Core;
using DriverManager.Core.Composition;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Observability;
using DriverManager.Core.Retention;
using DriverManager.Core.Settings;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length > 0 && string.Equals(args[0], "doctor", StringComparison.OrdinalIgnoreCase))
{
    // doctor é estritamente somente leitura: não cria logger/auditoria em disco.
    return await DoctorCommand.RunAsync(args[1..], DoctorService.CreateDefault());
}

using var logger = new FileAppLogger();
AppLog.Current = logger;
using var audit = new FileOperationAuditLogger();
OperationAudit.Current = audit;

if (args.Length == 0 || IsHelpFlag(args[0]))
{
    PrintHelp();
    return 0;
}

if (args[0] is "--version" or "-v")
{
    Console.WriteLine(AppVersion.CliText);
    return 0;
}

string command = args[0].ToLowerInvariant();
string[] commandArgs = args[1..];
OperationAudit.BeginCorrelation();

AppLog.Info("cli.start", "Executando comando da CLI.", new Dictionary<string, object?> { ["command"] = command });

var services = AppServiceGraph.Create();

int exitCode;
try
{
    exitCode = command switch
    {
        "inventory" => await InventoryCommand.RunAsync(commandArgs, services.Scanner, services.ExportService),
        "scan" => await ScanCommand.RunAsync(commandArgs, services.Scanner, services.Repository, services.RankingEngine),
        "backup" => await BackupCommand.RunAsync(commandArgs, services.Scanner, services.BackupService, services.PrivilegeChecker),
        "update" => await UpdateCommand.RunAsync(commandArgs, services.Scanner, services.Repository, services.RankingEngine, services.Orchestrator, services.PrivilegeChecker),
        "install" => await InstallCommand.RunAsync(commandArgs, services.Orchestrator),
        "rollback" => await RollbackCommand.RunAsync(commandArgs, services.Orchestrator),
        "history" => await HistoryCommand.RunAsync(commandArgs, services.Repository, services.ExportService),
        "ignore" => await IgnoreCommand.RunAsync(commandArgs, services.Repository),
        "privacy" => await PrivacyCommand.RunAsync(commandArgs, services.PrivacyService),
        "cleanup" => await CleanupCommand.RunAsync(
            commandArgs,
            services.RetentionCleanupService,
            RetentionPolicy.FromSettings(await new JsonSettingsStore().LoadAsync())),
        _ => HandleUnknownCommand(args[0])
    };

    bool isPrivacyErase = command == "privacy" &&
        commandArgs.Length > 0 &&
        string.Equals(commandArgs[0], "erase", StringComparison.OrdinalIgnoreCase);
    if (!isPrivacyErase)
    {
        AppLog.Info(
            "cli.complete",
            "Comando da CLI concluido.",
            new Dictionary<string, object?> { ["command"] = command, ["exitCode"] = exitCode });
    }
}
catch (Exception ex)
{
    AppLog.Error("cli.fatal", "Falha nao tratada na CLI.", ex, new Dictionary<string, object?> { ["command"] = command });
    Console.Error.WriteLine($"Erro inesperado. Detalhes em '{FileAppLogger.GetDefaultDirectory()}'.");
    exitCode = 1;
}

return exitCode;

static bool IsHelpFlag(string arg) =>
    arg is "--help" or "-h" or "help";

static int HandleUnknownCommand(string unknown)
{
    Console.Error.WriteLine($"Comando desconhecido: '{unknown}'.");
    PrintHelp();
    return 1;
}

static void PrintHelp()
{
    Console.WriteLine("""
        driver-manager — Gerenciador pessoal de drivers (Windows)

        Uso:
          driver-manager <comando> [opções]

        Comandos disponíveis:
          inventory   Lista dispositivos PnP, Hardware IDs e drivers instalados (export CSV/JSON)
          scan        Busca atualizações, drivers ausentes/com erro e game runtimes
          backup      Exporta drivers instalados e cria Ponto de Restauração [Admin]
          update      Atualiza drivers selecionados com backup e validação [Admin]
          install     Instala pacote local (.inf, .cab, .zip) validado [Admin]
          rollback    Restaura driver anterior a partir de um backup do histórico [Admin]
          history     Exibe histórico de instalações e rollbacks (export CSV/JSON)
          ignore      Gerencia dispositivos/pacotes ignorados
          privacy     Exporta, importa ou apaga dados pessoais locais (LGPD)
          cleanup     Aplica retenção configurável (cache, downloads temporários e backups)
          doctor      Diagnóstico somente leitura (versão, PnP, banco, fontes, rede, autostart, binário)

        Opções globais:
          -h, --help      Exibe esta ajuda
          -v, --version   Exibe a versão da CLI

        Use 'driver-manager <comando> --help' para ver as opções de um comando.
        """);
}
