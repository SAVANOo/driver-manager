using System.Text;
using DriverManager.Cli.Commands;
using DriverManager.Core.Backup;
using DriverManager.Core.Catalog;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;
using DriverManager.Core.System;

Console.OutputEncoding = Encoding.UTF8;

using var logger = new FileAppLogger();
AppLog.Current = logger;

if (args.Length == 0 || IsHelpFlag(args[0]))
{
    PrintHelp();
    return 0;
}

if (args[0] is "--version" or "-v")
{
    Console.WriteLine("driver-manager 0.2.0");
    return 0;
}

string command = args[0].ToLowerInvariant();
string[] commandArgs = args[1..];

AppLog.Info("cli.start", "Executando comando da CLI.", new Dictionary<string, object?> { ["command"] = command });

var repository = new SqliteStateRepository();
var scanner = new WmiHardwareScanner();
var rankingEngine = new VersionRankingEngine();
var processRunner = new SystemProcessRunner();
var privilegeChecker = new WindowsPrivilegeChecker();
var signatureValidator = new AuthenticodeSignatureValidator();
var restorePointService = new WmiRestorePointService();
var backupService = new PnpUtilBackupService(processRunner, repository, restorePointService);
using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(5) };
var downloader = new ResumableHttpDownloader(httpClient, signatureValidator);
var extractor = new WindowsPackageExtractor(processRunner);
var installer = new PnpUtilDriverInstaller(processRunner);
var orchestrator = new DriverUpdateOrchestrator(
    privilegeChecker,
    backupService,
    restorePointService,
    downloader,
    extractor,
    signatureValidator,
    installer,
    repository);

int exitCode;
try
{
    exitCode = command switch
    {
        "inventory" => await InventoryCommand.RunAsync(commandArgs, scanner),
        "scan" => await ScanCommand.RunAsync(commandArgs, scanner, repository, rankingEngine),
        "backup" => await BackupCommand.RunAsync(commandArgs, scanner, backupService, privilegeChecker),
        "update" => await UpdateCommand.RunAsync(commandArgs, scanner, repository, rankingEngine, orchestrator, privilegeChecker),
        "install" => await InstallCommand.RunAsync(commandArgs, orchestrator),
        "rollback" => await RollbackCommand.RunAsync(commandArgs, orchestrator),
        "history" => await HistoryCommand.RunAsync(commandArgs, repository),
        "ignore" => await IgnoreCommand.RunAsync(commandArgs, repository),
        _ => HandleUnknownCommand(args[0])
    };

    AppLog.Info(
        "cli.complete",
        "Comando da CLI concluido.",
        new Dictionary<string, object?> { ["command"] = command, ["exitCode"] = exitCode });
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
          inventory   Lista dispositivos PnP, Hardware IDs e drivers instalados
          scan        Busca atualizações, drivers ausentes/com erro e game runtimes
          backup      Exporta drivers instalados e cria Ponto de Restauração [Admin]
          update      Atualiza drivers selecionados com backup e validação [Admin]
          install     Instala pacote local (.inf, .cab, .zip) validado [Admin]
          rollback    Restaura driver anterior a partir de um backup do histórico [Admin]
          history     Exibe histórico de instalações e rollbacks
          ignore      Gerencia dispositivos/pacotes ignorados

        Opções globais:
          -h, --help      Exibe esta ajuda
          -v, --version   Exibe a versão da CLI

        Use 'driver-manager <comando> --help' para ver as opções de um comando.
        """);
}
