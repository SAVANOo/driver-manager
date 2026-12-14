using System.Net.Http;
using DriverManager.Core.Backup;
using DriverManager.Core.Catalog;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Installation;
using DriverManager.Core.Persistence;
using DriverManager.Core.Privacy;
using DriverManager.Core.Retention;
using DriverManager.Core.Security;
using DriverManager.Core.System;

namespace DriverManager.Core.Composition;

/// <summary>
/// Composition root único do núcleo, compartilhado pela CLI e pelo app desktop.
/// Garante um grafo de dependências consistente (mesmas políticas, mesmos
/// validadores) e evita duplicação de <c>new</c> nos hosts.
/// </summary>
public sealed class AppServiceGraph : IDisposable
{
    public AppServiceGraph(
        SqliteStateRepository repository,
        IHardwareScanner scanner,
        IVersionRankingEngine rankingEngine,
        DriverScanCoordinator scanCoordinator,
        IPrivilegeChecker privilegeChecker,
        IRestorePointService restorePointService,
        IBackupService backupService,
        IResumableDownloader downloader,
        IPackageExtractor extractor,
        IDriverInstaller installer,
        ISignatureValidator signatureValidator,
        DriverUpdateOrchestrator orchestrator,
        PrivacyService privacyService,
        IRetentionCleanupService retentionCleanupService,
        IExportService exportService,
        HttpClient httpClient)
    {
        Repository = repository ?? throw new ArgumentNullException(nameof(repository));
        Scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        RankingEngine = rankingEngine ?? throw new ArgumentNullException(nameof(rankingEngine));
        ScanCoordinator = scanCoordinator ?? throw new ArgumentNullException(nameof(scanCoordinator));
        PrivilegeChecker = privilegeChecker ?? throw new ArgumentNullException(nameof(privilegeChecker));
        RestorePointService = restorePointService ?? throw new ArgumentNullException(nameof(restorePointService));
        BackupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
        Downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        Extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
        Installer = installer ?? throw new ArgumentNullException(nameof(installer));
        SignatureValidator = signatureValidator ?? throw new ArgumentNullException(nameof(signatureValidator));
        Orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        PrivacyService = privacyService ?? throw new ArgumentNullException(nameof(privacyService));
        RetentionCleanupService = retentionCleanupService ?? throw new ArgumentNullException(nameof(retentionCleanupService));
        ExportService = exportService ?? throw new ArgumentNullException(nameof(exportService));
        HttpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public SqliteStateRepository Repository { get; }

    public IHardwareScanner Scanner { get; }

    public IVersionRankingEngine RankingEngine { get; }

    public DriverScanCoordinator ScanCoordinator { get; }

    public IPrivilegeChecker PrivilegeChecker { get; }

    public IRestorePointService RestorePointService { get; }

    public IBackupService BackupService { get; }

    public IResumableDownloader Downloader { get; }

    public IPackageExtractor Extractor { get; }

    public IDriverInstaller Installer { get; }

    public ISignatureValidator SignatureValidator { get; }

    public DriverUpdateOrchestrator Orchestrator { get; }

    public PrivacyService PrivacyService { get; }

    public IRetentionCleanupService RetentionCleanupService { get; }

    public IExportService ExportService { get; }

    public HttpClient HttpClient { get; }

    public static AppServiceGraph Create(
        IHardwareScanner? hardwareScanner = null,
        SqliteStateRepository? repository = null)
    {
        repository ??= new SqliteStateRepository();
        IHardwareScanner innerScanner = hardwareScanner ?? new WmiHardwareScanner(PnpDataSourceSelector.CreateDefault());
        IHardwareScanner scanner = innerScanner is ICachedHardwareScanner
            ? innerScanner
            : new CachedHardwareScanner(innerScanner);
        var rankingEngine = new VersionRankingEngine();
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
            repository);

        return new AppServiceGraph(
            repository,
            scanner,
            rankingEngine,
            new DriverScanCoordinator(scanner, repository, rankingEngine),
            privilegeChecker,
            restorePointService,
            backupService,
            downloader,
            extractor,
            installer,
            signatureValidator,
            orchestrator,
            new PrivacyService(repository),
            new RetentionCleanupService(repository),
            new ExportService(),
            httpClient);
    }

    public void Dispose() => HttpClient.Dispose();
}
