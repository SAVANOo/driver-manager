using DriverManager.Core.Backup;
using DriverManager.Core.Catalog;
using System.Net.Http;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Security;
using DriverManager.Core.System;

namespace DriverManager.Desktop.Elevation;

/// <summary>
/// Composição única de serviços do aplicativo desktop. Evita duplicar o grafo de
/// dependências entre a janela principal e o host de operações elevadas.
/// </summary>
public sealed record DesktopServices(
    SqliteStateRepository Repository,
    IHardwareScanner Scanner,
    DriverScanCoordinator ScanCoordinator,
    IPrivilegeChecker PrivilegeChecker,
    IRestorePointService RestorePointService,
    IBackupService BackupService,
    DriverUpdateOrchestrator Orchestrator,
    HttpClient HttpClient)
{
    public static DesktopServices Create()
    {
        var repository = new SqliteStateRepository();
        var scanner = new WmiHardwareScanner();
        var privilegeChecker = new WindowsPrivilegeChecker();
        var processRunner = new SystemProcessRunner();
        var signatureValidator = new AuthenticodeSignatureValidator();
        var restorePointService = new WmiRestorePointService();
        var backupService = new PnpUtilBackupService(processRunner, repository, restorePointService);
        var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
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
            repository,
            new ComWuaInstaller());

        return new DesktopServices(
            repository,
            scanner,
            new DriverScanCoordinator(scanner, repository, new VersionRankingEngine()),
            privilegeChecker,
            restorePointService,
            backupService,
            orchestrator,
            httpClient);
    }
}
