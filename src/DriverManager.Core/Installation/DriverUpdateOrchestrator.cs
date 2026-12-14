using DriverManager.Core.Backup;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Core.Installation;

/// <summary>
/// Represents the orchestration result record.
/// </summary>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="RebootRequired">The reboot required value.</param>
/// <param name="HistoryId">The history id value.</param>
/// <param name="Message">The message value.</param>
/// <param name="ErrorCode">The error code value.</param>
/// <summary>
/// Represents the orchestration result record.
/// </summary>
public sealed record OrchestrationResult(
    bool Succeeded,
    bool RebootRequired,
    long? HistoryId,
    string Message,
    ErrorCode ErrorCode = ErrorCode.None);

/// <summary>
/// Coordinates the strict safety pipeline: privilege check, backup, restore point,
/// download, Authenticode validation, installation, history persistence, and rollback.
/// </summary>
public sealed class DriverUpdateOrchestrator
{
    private readonly IPrivilegeChecker _privilegeChecker;
    private readonly IBackupService _backupService;
    private readonly IRestorePointService _restorePointService;
    private readonly IResumableDownloader _downloader;
    private readonly IPackageExtractor _extractor;
    private readonly ISignatureValidator _signatureValidator;
    private readonly IDriverInstaller _installer;
    private readonly IStateRepository _repository;
    private readonly IWuaInstaller _wuaInstaller;
    private readonly IAppLogger _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="DriverUpdateOrchestrator"/>.
    /// </summary>
    public DriverUpdateOrchestrator(
        IPrivilegeChecker privilegeChecker,
        IBackupService backupService,
        IRestorePointService restorePointService,
        IResumableDownloader downloader,
        IPackageExtractor extractor,
        ISignatureValidator signatureValidator,
        IDriverInstaller installer,
        IStateRepository repository,
        IWuaInstaller? wuaInstaller = null,
        IAppLogger? logger = null)
    {
        _privilegeChecker = privilegeChecker ?? throw new ArgumentNullException(nameof(privilegeChecker));
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
        _restorePointService = restorePointService ?? throw new ArgumentNullException(nameof(restorePointService));
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        _extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
        _signatureValidator = signatureValidator ?? throw new ArgumentNullException(nameof(signatureValidator));
        _installer = installer ?? throw new ArgumentNullException(nameof(installer));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _wuaInstaller = wuaInstaller ?? new ComWuaInstaller();
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    /// <summary>
    /// Executes the apply candidate operation asynchronously.
    /// </summary>
    public async Task<OrchestrationResult> ApplyCandidateAsync(
        DriverCandidate candidate,
        bool dryRun,
        bool createRestorePoint = true,
        IProgress<InstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string? correlationId = OperationAudit.CorrelationId ?? OperationAudit.BeginCorrelation();
        try
        {
            OrchestrationResult result = await ApplyCandidateCoreAsync(candidate, dryRun, createRestorePoint, progress, cancellationToken);
            OperationAudit.Record(
                "install.candidate",
                ResultLabel(result, dryRun),
                new Dictionary<string, object?>
                {
                    ["packageId"] = candidate.Package.PackageId,
                    ["source"] = candidate.Package.Source.ToString(),
                    ["dryRun"] = dryRun,
                    ["historyId"] = result.HistoryId,
                    ["rebootRequired"] = result.RebootRequired
                },
                correlationId);
            return result;
        }
        catch (Exception ex)
        {
            OperationAudit.Record(
                "install.candidate",
                "failed",
                new Dictionary<string, object?>
                {
                    ["packageId"] = candidate.Package.PackageId,
                    ["errorType"] = ex.GetType().Name
                },
                correlationId);
            throw;
        }
    }

    private async Task<OrchestrationResult> ApplyCandidateCoreAsync(
        DriverCandidate candidate,
        bool dryRun,
        bool createRestorePoint,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        string deviceId = candidate.InventoryItem?.Device.DeviceId ?? candidate.Package.PackageId;
        string deviceName = candidate.InventoryItem?.Device.Name ?? candidate.Package.Title;
        string? prevVersion = candidate.InventoryItem?.InstalledDriver?.DriverVersion;

        _logger.Log(
            LogLevel.Debug,
            "install.start",
            "Iniciando aplicacao de candidato.",
            new Dictionary<string, object?>
            {
                ["packageId"] = candidate.Package.PackageId,
                ["source"] = candidate.Package.Source.ToString(),
                ["dryRun"] = dryRun,
                ["createRestorePoint"] = createRestorePoint
            });

        if (dryRun)
        {
            string action = !string.IsNullOrWhiteSpace(candidate.Package.InstallCommand)
                ? $"Executar '{candidate.Package.InstallCommand}'"
                : !string.IsNullOrWhiteSpace(candidate.Package.DownloadUrl)
                    ? $"Baixar '{candidate.Package.DownloadUrl}', validar Authenticode e instalar via pnputil"
                    : candidate.Package.Source == ProviderSource.WindowsUpdate
                        ? "Baixar e instalar via Windows Update Agent (WUA COM)"
                        : "Instalar via Windows Update / pnputil";

            return new OrchestrationResult(
                Succeeded: true,
                RebootRequired: false,
                HistoryId: null,
                Message: $"[DRY-RUN] {deviceName}: Backup={candidate.InventoryItem?.InstalledDriver?.InfName ?? "N/A"}, RestorePoint={createRestorePoint}, Ação={action}");
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            _logger.Log(LogLevel.Warning, "install.blocked", "Instalacao bloqueada por falta de privilegios de Administrador.");
            return new OrchestrationResult(
                Succeeded: false,
                RebootRequired: false,
                HistoryId: null,
                Message: "Operação bloqueada: privilégios de Administrador são obrigatórios para instalar drivers.",
                ErrorCode: ErrorCode.NotAdministrator);
        }

        string? backupPath = null;
        if (candidate.InventoryItem?.InstalledDriver?.InfName is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Backup, $"Criando backup de '{deviceName}'..."));
            BackupExecutionResult backupResult = await _backupService.BackupDeviceAsync(
                candidate.InventoryItem,
                outputDirectory: null,
                createRestorePoint: createRestorePoint,
                cancellationToken: cancellationToken);

            if (!backupResult.Succeeded)
            {
                return await RecordFailureAsync(
                    deviceId,
                    deviceName,
                    prevVersion,
                    candidate.Package.Version,
                    null,
                    $"Falha no backup obrigatório: {backupResult.Message}",
                    backupResult.ErrorCode == ErrorCode.None ? ErrorCode.BackupFailed : backupResult.ErrorCode,
                    cancellationToken);
            }

            backupPath = backupResult.CreatedBackups.Count > 0
                ? backupResult.CreatedBackups[0].BackupDirectory
                : null;
        }
        else if (createRestorePoint)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Backup, $"Criando ponto de restauração para '{deviceName}'..."));
            await _restorePointService.CreateRestorePointAsync(
                $"DriverManager Pre-Update: {deviceName}",
                cancellationToken);
        }

        InstallExecutionResult installResult;

        if (!string.IsNullOrWhiteSpace(candidate.Package.InstallCommand))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Validation, $"Validando comando de instalação de '{deviceName}'..."));
            OperationResult<string> validation = InstallCommandPolicy.Validate(candidate.Package.InstallCommand);
            if (!validation.Succeeded)
            {
                return await RecordFailureAsync(
                    deviceId,
                    deviceName,
                    prevVersion,
                    candidate.Package.Version,
                    backupPath,
                    $"Instalação bloqueada: comando de instalação rejeitado ({validation.Message}).",
                    validation.ErrorCode,
                    cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Installation, $"Instalando '{deviceName}'..."));
            installResult = await _installer.InstallCommandAsync(candidate.Package.InstallCommand, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(candidate.Package.DownloadUrl))
        {
            string workDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DriverManager",
                "downloads",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDir);

            string fileName = Path.GetFileName(new Uri(candidate.Package.DownloadUrl).AbsolutePath);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = "driver-package.cab";
            }

            string downloadedFile = Path.Combine(workDir, fileName);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Download, $"Baixando pacote de '{deviceName}'..."));
            await _downloader.DownloadAsync(
                candidate.Package.DownloadUrl,
                downloadedFile,
                candidate.Package.ChecksumSha256,
                progress: null,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Validation, $"Validando assinatura de '{deviceName}'..."));
            SignatureStatus sigStatus = _signatureValidator.VerifyAuthenticode(downloadedFile);
            if (sigStatus != SignatureStatus.Valid)
            {
                return await RecordFailureAsync(
                    deviceId,
                    deviceName,
                    prevVersion,
                    candidate.Package.Version,
                    backupPath,
                    $"Instalação bloqueada: assinatura Authenticode inválida ou ausente ({sigStatus}).",
                    ErrorCode.InvalidSignature,
                    cancellationToken);
            }

            IReadOnlyList<string> infFiles = await _extractor.ExtractAndFindInfFilesAsync(
                downloadedFile,
                Path.Combine(workDir, "extracted"),
                cancellationToken);

            if (infFiles.Count == 0)
            {
                return await RecordFailureAsync(
                    deviceId,
                    deviceName,
                    prevVersion,
                    candidate.Package.Version,
                    backupPath,
                    "Nenhum arquivo .inf encontrado no pacote baixado.",
                    ErrorCode.NoInfFound,
                    cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Installation, $"Instalando '{deviceName}'..."));
            installResult = await _installer.InstallInfAsync(infFiles[0], cancellationToken);
        }
        else if (candidate.Package.Source == ProviderSource.WindowsUpdate &&
                 candidate.Package.PackageId.StartsWith("wua:", StringComparison.OrdinalIgnoreCase))
        {
            string updateId = candidate.Package.PackageId["wua:".Length..];
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Installation, $"Instalando '{deviceName}' via Windows Update..."));
            installResult = await _wuaInstaller.InstallByUpdateIdAsync(updateId, cancellationToken);
        }
        else
        {
            return await RecordFailureAsync(
                deviceId,
                deviceName,
                prevVersion,
                candidate.Package.Version,
                backupPath,
                "Pacote não possui DownloadUrl nem InstallCommand disponível para instalação automática.",
                ErrorCode.UnsupportedPackage,
                cancellationToken);
        }

        OperationStatus finalStatus = installResult.Succeeded ? OperationStatus.Success : OperationStatus.Failed;
        bool rollbackAvailable = installResult.Succeeded && !string.IsNullOrWhiteSpace(backupPath);

        long historyId = await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            Id: 0,
            DeviceId: deviceId,
            DeviceName: deviceName,
            PreviousVersion: prevVersion,
            NewVersion: candidate.Package.Version,
            BackupPath: backupPath,
            OperationDate: DateTimeOffset.UtcNow,
            Status: finalStatus,
            RollbackAvailable: rollbackAvailable,
            Notes: installResult.Output), cancellationToken);

        _logger.Log(
            LogLevel.Information,
            "install.complete",
            installResult.Succeeded ? "Instalacao concluida." : "Instalacao falhou.",
            new Dictionary<string, object?>
            {
                ["historyId"] = historyId,
                ["rebootRequired"] = installResult.RebootRequired,
                ["succeeded"] = installResult.Succeeded
            });

        return new OrchestrationResult(
            Succeeded: installResult.Succeeded,
            RebootRequired: installResult.RebootRequired,
            HistoryId: historyId,
            Message: installResult.Succeeded
                ? $"'{deviceName}' atualizado com sucesso."
                : $"Falha ao instalar '{deviceName}'. Consulte o histórico e o log para o detalhe técnico.",
            ErrorCode: installResult.Succeeded
                ? ErrorCode.None
                : installResult.ErrorCode == ErrorCode.None ? ErrorCode.InstallFailed : installResult.ErrorCode);
    }

    /// <summary>
    /// Executes the install local package operation asynchronously.
    /// </summary>
    public async Task<OrchestrationResult> InstallLocalPackageAsync(
        string localPath,
        bool dryRun,
        bool createRestorePoint = true,
        IProgress<InstallProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string? correlationId = OperationAudit.CorrelationId ?? OperationAudit.BeginCorrelation();
        try
        {
            OrchestrationResult result = await InstallLocalPackageCoreAsync(localPath, dryRun, createRestorePoint, progress, cancellationToken);
            OperationAudit.Record(
                "install.local",
                ResultLabel(result, dryRun),
                new Dictionary<string, object?>
                {
                    ["packageFile"] = Path.GetFileName(localPath),
                    ["dryRun"] = dryRun,
                    ["historyId"] = result.HistoryId,
                    ["rebootRequired"] = result.RebootRequired
                },
                correlationId);
            return result;
        }
        catch (Exception ex)
        {
            OperationAudit.Record(
                "install.local",
                "failed",
                new Dictionary<string, object?>
                {
                    ["packageFile"] = Path.GetFileName(localPath),
                    ["errorType"] = ex.GetType().Name
                },
                correlationId);
            throw;
        }
    }

    private async Task<OrchestrationResult> InstallLocalPackageCoreAsync(
        string localPath,
        bool dryRun,
        bool createRestorePoint,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
        {
            return new OrchestrationResult(false, false, null, $"Arquivo não encontrado: '{localPath}'.", ErrorCode.LocalFileNotFound);
        }

        if (dryRun)
        {
            return new OrchestrationResult(
                Succeeded: true,
                RebootRequired: false,
                HistoryId: null,
                Message: $"[DRY-RUN] Validaria assinatura e instalaria pacote local '{localPath}' (RestorePoint={createRestorePoint}).");
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            return new OrchestrationResult(
                false,
                false,
                null,
                "Operação bloqueada: privilégios de Administrador são obrigatórios para instalar pacotes.",
                ErrorCode.NotAdministrator);
        }

        string ext = Path.GetExtension(localPath);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new InstallProgress(InstallPhase.Validation, $"Validando pacote local '{Path.GetFileName(localPath)}'..."));
        if (!ext.Equals(".inf", StringComparison.OrdinalIgnoreCase))
        {
            SignatureStatus sigStatus = _signatureValidator.VerifyAuthenticode(localPath);
            if (sigStatus != SignatureStatus.Valid)
            {
                return await RecordFailureAsync(
                    "LOCAL",
                    Path.GetFileName(localPath),
                    null,
                    null,
                    null,
                    $"Instalação bloqueada: assinatura Authenticode inválida ou ausente ({sigStatus}).",
                    ErrorCode.InvalidSignature,
                    cancellationToken);
            }
        }
        else
        {
            string dir = Path.GetDirectoryName(localPath) ?? ".";
            string[] catalogs = Directory.GetFiles(dir, "*.cat");
            bool hasValidCat = catalogs.Any(c => _signatureValidator.VerifyAuthenticode(c) == SignatureStatus.Valid);
            if (!hasValidCat)
            {
                return await RecordFailureAsync(
                    "LOCAL",
                    Path.GetFileName(localPath),
                    null,
                    null,
                    null,
                    "Instalação bloqueada: arquivo .inf local sem catálogo (.cat) com assinatura Authenticode válida.",
                    ErrorCode.LocalInfUnsigned,
                    cancellationToken);
            }
        }

        if (createRestorePoint)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(new InstallProgress(InstallPhase.Backup, "Criando ponto de restauração..."));
            await _restorePointService.CreateRestorePointAsync(
                $"DriverManager Local Install: {Path.GetFileName(localPath)}",
                cancellationToken);
        }

        string targetInf = localPath;
        if (!ext.Equals(".inf", StringComparison.OrdinalIgnoreCase))
        {
            string extractDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DriverManager",
                "staging",
                Guid.NewGuid().ToString("N"));
            IReadOnlyList<string> infs = await _extractor.ExtractAndFindInfFilesAsync(localPath, extractDir, cancellationToken);
            if (infs.Count == 0)
            {
                return await RecordFailureAsync(
                    "LOCAL",
                    Path.GetFileName(localPath),
                    null,
                    null,
                    null,
                    "Nenhum arquivo .inf encontrado no pacote.",
                    ErrorCode.NoInfFound,
                    cancellationToken);
            }

            targetInf = infs[0];
        }

        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new InstallProgress(InstallPhase.Installation, $"Instalando pacote local '{Path.GetFileName(localPath)}'..."));
        InstallExecutionResult result = await _installer.InstallInfAsync(targetInf, cancellationToken);
        long historyId = await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            Id: 0,
            DeviceId: "LOCAL",
            DeviceName: Path.GetFileName(localPath),
            PreviousVersion: null,
            NewVersion: null,
            BackupPath: null,
            OperationDate: DateTimeOffset.UtcNow,
            Status: result.Succeeded ? OperationStatus.Success : OperationStatus.Failed,
            RollbackAvailable: false,
            Notes: result.Output), cancellationToken);

        return new OrchestrationResult(
            result.Succeeded,
            result.RebootRequired,
            historyId,
            result.Succeeded ? $"Pacote '{localPath}' instalado com sucesso." : $"Falha na instalação: {result.Output}",
            result.Succeeded
                ? ErrorCode.None
                : result.ErrorCode == ErrorCode.None ? ErrorCode.InstallFailed : result.ErrorCode);
    }

    /// <summary>
    /// Executes the rollback operation asynchronously.
    /// </summary>
    public async Task<OrchestrationResult> RollbackAsync(
        long historyId,
        bool dryRun,
        CancellationToken cancellationToken = default)
    {
        string? correlationId = OperationAudit.CorrelationId ?? OperationAudit.BeginCorrelation();
        try
        {
            OrchestrationResult result = await RollbackCoreAsync(historyId, dryRun, cancellationToken);
            OperationAudit.Record(
                "rollback",
                ResultLabel(result, dryRun),
                new Dictionary<string, object?>
                {
                    ["historyId"] = historyId,
                    ["dryRun"] = dryRun,
                    ["rebootRequired"] = result.RebootRequired
                },
                correlationId);
            return result;
        }
        catch (Exception ex)
        {
            OperationAudit.Record(
                "rollback",
                "failed",
                new Dictionary<string, object?>
                {
                    ["historyId"] = historyId,
                    ["errorType"] = ex.GetType().Name
                },
                correlationId);
            throw;
        }
    }

    private async Task<OrchestrationResult> RollbackCoreAsync(
        long historyId,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        UpdateHistoryEntry? entry = await _repository.GetHistoryByIdAsync(historyId, cancellationToken);
        if (entry is null)
        {
            return new OrchestrationResult(false, false, null, $"Registro de histórico #{historyId} não encontrado.", ErrorCode.HistoryNotFound);
        }

        if (!entry.RollbackAvailable || string.IsNullOrWhiteSpace(entry.BackupPath))
        {
            return new OrchestrationResult(
                false,
                false,
                historyId,
                $"Registro #{historyId} ('{entry.DeviceName}') não possui backup disponível para rollback.",
                ErrorCode.RollbackBackupUnavailable);
        }

        if (dryRun)
        {
            return new OrchestrationResult(
                true,
                false,
                historyId,
                $"[DRY-RUN] Restauraria '{entry.DeviceName}' para a versão '{entry.PreviousVersion ?? "anterior"}' usando backup em '{entry.BackupPath}'.");
        }

        if (!_privilegeChecker.IsAdministrator())
        {
            return new OrchestrationResult(
                false,
                false,
                historyId,
                "Operação bloqueada: privilégios de Administrador são obrigatórios para rollback.",
                ErrorCode.NotAdministrator);
        }

        BackupRecord? backup = await _repository.GetLatestBackupForDeviceAsync(entry.DeviceId, cancellationToken)
            ?? new BackupRecord(0, entry.DeviceId, entry.DeviceName, "*.inf", entry.PreviousVersion, entry.BackupPath, entry.OperationDate);

        InstallExecutionResult result = await _installer.RollbackFromBackupAsync(backup, cancellationToken);
        if (!result.Succeeded)
        {
            return new OrchestrationResult(
                false,
                false,
                historyId,
                $"Falha no rollback: {result.Output}",
                result.ErrorCode == ErrorCode.None ? ErrorCode.RollbackFailed : result.ErrorCode);
        }

        await _repository.UpdateHistoryStatusAsync(
            historyId,
            OperationStatus.RolledBack,
            rollbackAvailable: false,
            notes: $"Rollback executado em {DateTimeOffset.UtcNow:O}",
            cancellationToken: cancellationToken);

        return new OrchestrationResult(
            Succeeded: true,
            RebootRequired: result.RebootRequired,
            HistoryId: historyId,
            Message: $"Rollback de '{entry.DeviceName}' concluído com sucesso.");
    }

    private static string ResultLabel(OrchestrationResult result, bool dryRun) =>
        !result.Succeeded ? "failed" : dryRun ? "dry-run" : "success";

    private async Task<OrchestrationResult> RecordFailureAsync(
        string deviceId,
        string deviceName,
        string? previousVersion,
        string? newVersion,
        string? backupPath,
        string message,
        ErrorCode errorCode,
        CancellationToken cancellationToken)
    {
        long historyId = await _repository.AddHistoryAsync(new UpdateHistoryEntry(
            Id: 0,
            DeviceId: deviceId,
            DeviceName: deviceName,
            PreviousVersion: previousVersion,
            NewVersion: newVersion,
            BackupPath: backupPath,
            OperationDate: DateTimeOffset.UtcNow,
            Status: OperationStatus.Failed,
            RollbackAvailable: !string.IsNullOrWhiteSpace(backupPath),
            Notes: message), cancellationToken);

        _logger.Log(
            LogLevel.Error,
            "install.failed",
            message,
            new Dictionary<string, object?> { ["historyId"] = historyId, ["deviceId"] = deviceId });

        return new OrchestrationResult(false, false, historyId, message, errorCode);
    }
}
