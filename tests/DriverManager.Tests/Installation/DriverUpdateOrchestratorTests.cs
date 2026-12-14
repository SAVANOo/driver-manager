using DriverManager.Core.Backup;
using DriverManager.Core.Installation;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Installation;

public sealed class DriverUpdateOrchestratorTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStateRepository _repository;

    public DriverUpdateOrchestratorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-orch-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _repository = new SqliteStateRepository(Path.Combine(_tempDir, "state.db"));
    }

    [Fact]
    public async Task ApplyCandidateAsync_DryRun_DoesNotRequireAdminOrModifySystem()
    {
        var orchestrator = CreateOrchestrator(
            isAdmin: false,
            signatureStatus: SignatureStatus.Valid);

        DriverCandidate candidate = CreateRemoteCandidate();
        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(candidate, dryRun: true);

        Assert.True(result.Succeeded);
        Assert.Equal(ErrorCode.None, result.ErrorCode);
        Assert.Empty(await _repository.GetHistoryAsync());
    }

    [Fact]
    public async Task ApplyCandidateAsync_WhenNotAdmin_BlocksExecution()
    {
        var orchestrator = CreateOrchestrator(
            isAdmin: false,
            signatureStatus: SignatureStatus.Valid);

        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(CreateRemoteCandidate(), dryRun: false);

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorCode.NotAdministrator, result.ErrorCode);
    }

    [Fact]
    public async Task ApplyCandidateAsync_WhenSignatureInvalid_BlocksInstallAfterBackup()
    {
        var installer = new FakeInstaller();
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Unsigned,
            installer: installer);

        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(CreateRemoteCandidate(), dryRun: false);

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorCode.InvalidSignature, result.ErrorCode);
        Assert.False(installer.InstallInfCalled);
    }

    [Fact]
    public async Task ApplyCandidateAsync_AndRollback_SucceedsEndToEnd()
    {
        var installer = new FakeInstaller();
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Valid,
            installer: installer,
            backupDir: Path.Combine(_tempDir, "backup"));

        OrchestrationResult updateResult = await orchestrator.ApplyCandidateAsync(CreateRemoteCandidate(), dryRun: false);

        Assert.True(updateResult.Succeeded);
        Assert.NotNull(updateResult.HistoryId);
        Assert.True(installer.InstallInfCalled);

        UpdateHistoryEntry? entry = await _repository.GetHistoryByIdAsync(updateResult.HistoryId!.Value);
        Assert.NotNull(entry);
        Assert.Equal(OperationStatus.Success, entry!.Status);
        Assert.True(entry.RollbackAvailable);

        OrchestrationResult rollbackResult = await orchestrator.RollbackAsync(entry.Id, dryRun: false);
        Assert.True(rollbackResult.Succeeded);
        Assert.True(installer.RollbackCalled);

        UpdateHistoryEntry? rolledBackEntry = await _repository.GetHistoryByIdAsync(entry.Id);
        Assert.Equal(OperationStatus.RolledBack, rolledBackEntry!.Status);
        Assert.False(rolledBackEntry.RollbackAvailable);
    }

    [Fact]
    public async Task ApplyCandidateAsync_ReportsProgressForEachPhaseInOrder()
    {
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Valid,
            backupDir: Path.Combine(_tempDir, "backup-progress"));
        var reported = new List<InstallProgress>();
        var progress = new InlineProgress<InstallProgress>(reported.Add);

        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(
            CreateRemoteCandidate(),
            dryRun: false,
            createRestorePoint: true,
            cancellationToken: CancellationToken.None,
            progress: progress);

        Assert.True(result.Succeeded);
        Assert.Equal(
            [InstallPhase.Backup, InstallPhase.Download, InstallPhase.Validation, InstallPhase.Installation],
            reported.Select(static p => p.Phase).ToArray());
        Assert.All(reported, static p => Assert.Equal(1, p.ItemIndex));
        Assert.All(reported, static p => Assert.Equal(1, p.TotalItems));
        Assert.True(reported[^1].Percentage > reported[0].Percentage);
    }

    [Fact]
    public async Task ApplyCandidateAsync_WhenCancelled_ThrowsWithoutInstalling()
    {
        var installer = new FakeInstaller();
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Valid,
            installer: installer);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            orchestrator.ApplyCandidateAsync(
                CreateRemoteCandidate(),
                dryRun: false,
                createRestorePoint: true,
                cancellationToken: cts.Token));

        Assert.False(installer.InstallInfCalled);
    }

    [Fact]
    public async Task ApplyCandidateAsync_WindowsUpdateCandidate_UsesWuaInstallerAndPersistsHistory()
    {
        var wuaInstaller = new FakeWuaInstaller();
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Valid,
            wuaInstaller: wuaInstaller);

        var item = new DeviceInventoryItem(
            new Device(@"UEFI\RES_{123}", "ASUS TUF Gaming F16 UEFI", "ASUS", "Firmware", [@"UEFI\RES_{123}"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("10.1.2.332", new DateOnly(2025, 1, 1), "ASUS", "oem69.inf", true));

        var package = new DriverPackage(
            "wua:bd06326b-af09-4dba-a520-5b85af7d4e78",
            ProviderSource.WindowsUpdate,
            "ASUS TUF Gaming F16 UEFI",
            "ASUS",
            [@"UEFI\RES_{123}"],
            "10.1.2.341",
            new DateOnly(2026, 10, 1),
            null,
            null,
            SignatureStatus.Valid,
            true);

        var candidate = new DriverCandidate(item, package, UpdateClassification.Outdated, 500, "Hardware ID");

        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(candidate, dryRun: false);

        Assert.True(result.Succeeded);
        Assert.True(result.RebootRequired);
        Assert.Equal("bd06326b-af09-4dba-a520-5b85af7d4e78", wuaInstaller.LastUpdateId);
        Assert.NotNull(result.HistoryId);
    }

    [Fact]
    public async Task ApplyCandidateAsync_WhenInstallCommandIsNotAllowlisted_BlocksAndDoesNotInstall()
    {
        var installer = new FakeInstaller();
        var orchestrator = CreateOrchestrator(
            isAdmin: true,
            signatureStatus: SignatureStatus.Valid,
            installer: installer);

        var item = new DeviceInventoryItem(
            new Device(@"PCI\VEN_10DE&DEV_28E1", "NVIDIA RTX 4050", "NVIDIA", "Display", [@"PCI\VEN_10DE&DEV_28E1"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("32.0.15.7200", new DateOnly(2025, 1, 1), "NVIDIA", "oem23.inf", true));

        var package = new DriverPackage(
            "winget:Microsoft.VCRedist.2015+.x64",
            ProviderSource.GameRuntime,
            "Visual C++ Redistributable",
            "Microsoft",
            [],
            "Latest",
            null,
            null,
            null,
            SignatureStatus.Valid,
            IsWhql: false,
            InstallCommand: "powershell.exe -Command Remove-Item -Recurse C:\\Windows",
            IsOptional: false);

        var candidate = new DriverCandidate(item, package, UpdateClassification.Outdated, 500, "GameRuntime");

        OrchestrationResult result = await orchestrator.ApplyCandidateAsync(candidate, dryRun: false);

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorCode.InstallCommandRejected, result.ErrorCode);
        Assert.False(installer.InstallCommandCalled);
    }

    private DriverUpdateOrchestrator CreateOrchestrator(
        bool isAdmin,
        SignatureStatus signatureStatus,
        FakeInstaller? installer = null,
        string? backupDir = null,
        IWuaInstaller? wuaInstaller = null)
    {
        string effectiveBackupDir = backupDir ?? Path.Combine(_tempDir, "bkp");
        Directory.CreateDirectory(effectiveBackupDir);

        return new DriverUpdateOrchestrator(
            new FakePrivilegeChecker(isAdmin),
            new FakeBackupService(_repository, effectiveBackupDir),
            new FakeRestorePointService(),
            new FakeDownloader(),
            new FakeExtractor(Path.Combine(_tempDir, "driver.inf")),
            new FakeSignatureValidator(signatureStatus),
            installer ?? new FakeInstaller(),
            _repository,
            wuaInstaller);
    }

    private static DriverCandidate CreateRemoteCandidate()
    {
        var item = new DeviceInventoryItem(
            new Device(@"PCI\VEN_10DE&DEV_28E1", "NVIDIA RTX 4050", "NVIDIA", "Display", [@"PCI\VEN_10DE&DEV_28E1"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("32.0.15.7200", new DateOnly(2025, 1, 1), "NVIDIA", "oem23.inf", true));

        var package = new DriverPackage(
            "muc:123",
            ProviderSource.MicrosoftUpdateCatalog,
            "NVIDIA Display 32.0.16.2140",
            "NVIDIA",
            [@"PCI\VEN_10DE&DEV_28E1"],
            "32.0.16.2140",
            new DateOnly(2026, 11, 21),
            "https://example.com/driver.cab",
            null,
            SignatureStatus.Valid,
            true);

        return new DriverCandidate(item, package, UpdateClassification.Outdated, 500, "Hardware ID");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class FakePrivilegeChecker(bool isAdmin) : IPrivilegeChecker
    {
        public bool IsAdministrator() => isAdmin;
    }

    private sealed class FakeRestorePointService : IRestorePointService
    {
        public Task<RestorePointResult> CreateRestorePointAsync(string description, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RestorePointResult(RestorePointOutcome.Created, "OK"));
    }

    private sealed class FakeBackupService(IStateRepository repo, string backupDir) : IBackupService
    {
        public async Task<BackupExecutionResult> BackupDeviceAsync(
            DeviceInventoryItem item,
            string? outputDirectory = null,
            bool createRestorePoint = true,
            CancellationToken cancellationToken = default)
        {
            var record = new BackupRecord(0, item.Device.DeviceId, item.Device.Name, "oem23.inf", item.InstalledDriver?.DriverVersion, backupDir, DateTimeOffset.UtcNow);
            long id = await repo.AddBackupAsync(record, cancellationToken);
            return new BackupExecutionResult(true, [record with { Id = id }], null, "OK");
        }

        public Task<BackupExecutionResult> BackupAllAsync(string? outputDirectory = null, bool createRestorePoint = true, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    private sealed class FakeDownloader : IResumableDownloader
    {
        public async Task<string> DownloadAsync(string url, string destinationPath, string? expectedSha256 = null, IProgress<DownloadBytesProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            await File.WriteAllTextAsync(destinationPath, "fake-cab", cancellationToken);
            return destinationPath;
        }
    }

    private sealed class FakeExtractor(string infPath) : IPackageExtractor
    {
        public async Task<IReadOnlyList<string>> ExtractAndFindInfFilesAsync(string packagePath, string extractDirectory, CancellationToken cancellationToken = default)
        {
            await File.WriteAllTextAsync(infPath, "[Version]", cancellationToken);
            return [infPath];
        }
    }

    private sealed class FakeSignatureValidator(SignatureStatus status) : ISignatureValidator
    {
        public SignatureStatus VerifyAuthenticode(string filePath) => status;
        public Task<bool> VerifyChecksumAsync(string filePath, string expectedSha256, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class FakeInstaller : IDriverInstaller
    {
        public bool InstallInfCalled { get; private set; }
        public bool RollbackCalled { get; private set; }
        public bool InstallCommandCalled { get; private set; }

        public Task<InstallExecutionResult> InstallInfAsync(string infPath, CancellationToken cancellationToken = default)
        {
            InstallInfCalled = true;
            return Task.FromResult(new InstallExecutionResult(true, false, "Installed"));
        }

        public Task<InstallExecutionResult> InstallCommandAsync(string commandLine, CancellationToken cancellationToken = default)
        {
            InstallCommandCalled = true;
            return Task.FromResult(new InstallExecutionResult(true, false, "Installed command"));
        }

        public Task<InstallExecutionResult> RollbackFromBackupAsync(BackupRecord backup, CancellationToken cancellationToken = default)
        {
            RollbackCalled = true;
            return Task.FromResult(new InstallExecutionResult(true, false, "Rolled back"));
        }
    }

    private sealed class FakeWuaInstaller : IWuaInstaller
    {
        public string? LastUpdateId { get; private set; }

        public Task<InstallExecutionResult> InstallByUpdateIdAsync(
            string updateId,
            CancellationToken cancellationToken = default)
        {
            LastUpdateId = updateId;
            return Task.FromResult(new InstallExecutionResult(true, true, "WUA Installed"));
        }
    }
}
