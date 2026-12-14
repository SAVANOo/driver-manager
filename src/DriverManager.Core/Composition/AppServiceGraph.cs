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
    /// <summary>
    /// Initializes a new instance of <see cref="AppServiceGraph"/>.
    /// </summary>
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

    /// <summary>
    /// Gets or sets the repository.
    /// </summary>
    public SqliteStateRepository Repository { get; }

    /// <summary>
    /// Gets or sets the scanner.
    /// </summary>
    public IHardwareScanner Scanner { get; }

    /// <summary>
    /// Gets or sets the ranking engine.
    /// </summary>
    public IVersionRankingEngine RankingEngine { get; }

    /// <summary>
    /// Gets or sets the scan coordinator.
    /// </summary>
    public DriverScanCoordinator ScanCoordinator { get; }

    /// <summary>
    /// Gets or sets the privilege checker.
    /// </summary>
    public IPrivilegeChecker PrivilegeChecker { get; }

    /// <summary>
    /// Gets or sets the restore point service.
    /// </summary>
    public IRestorePointService RestorePointService { get; }

    /// <summary>
    /// Gets or sets the backup service.
    /// </summary>
    public IBackupService BackupService { get; }

    /// <summary>
    /// Gets or sets the downloader.
    /// </summary>
    public IResumableDownloader Downloader { get; }

    /// <summary>
    /// Gets or sets the extractor.
    /// </summary>
    public IPackageExtractor Extractor { get; }

    /// <summary>
    /// Gets or sets the installer.
    /// </summary>
    public IDriverInstaller Installer { get; }

    /// <summary>
    /// Gets or sets the signature validator.
    /// </summary>
    public ISignatureValidator SignatureValidator { get; }

    /// <summary>
    /// Gets or sets the orchestrator.
    /// </summary>
    public DriverUpdateOrchestrator Orchestrator { get; }

    /// <summary>
    /// Gets or sets the privacy service.
    /// </summary>
    public PrivacyService PrivacyService { get; }

    /// <summary>
    /// Gets or sets the retention cleanup service.
    /// </summary>
    public IRetentionCleanupService RetentionCleanupService { get; }

    /// <summary>
    /// Gets or sets the export service.
    /// </summary>
    public IExportService ExportService { get; }

    /// <summary>
    /// Gets or sets the http client.
    /// </summary>
    public HttpClient HttpClient { get; }

    /// <summary>
    /// Executes the create operation.
    /// </summary>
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

    /// <summary>
    /// Executes the dispose operation.
    /// </summary>
    public void Dispose() => HttpClient.Dispose();
}
