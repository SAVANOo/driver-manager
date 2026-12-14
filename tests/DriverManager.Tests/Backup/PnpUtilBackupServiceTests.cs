using DriverManager.Core.Backup;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Results;
using DriverManager.Core.System;

namespace DriverManager.Tests.Backup;

public sealed class PnpUtilBackupServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStateRepository _repository;

    public PnpUtilBackupServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-bkp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _repository = new SqliteStateRepository(Path.Combine(_tempDir, "state.db"));
    }

    [Fact]
    public async Task BackupDeviceAsync_ExportsDriver_CreatesRestorePoint_AndPersistsMetadata()
    {
        var runner = new RecordingProcessRunner(new ProcessExecutionResult(0, "Exported", string.Empty));
        var restorePoint = new FakeRestorePointService();
        var service = new PnpUtilBackupService(runner, _repository, restorePoint);

        var item = new DeviceInventoryItem(
            new Device("PCI\\DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("32.0.16.2140", new DateOnly(2026, 11, 21), "NVIDIA", "oem23.inf", true));

        string outDir = Path.Combine(_tempDir, "out");
        BackupExecutionResult result = await service.BackupDeviceAsync(item, outDir, createRestorePoint: true);

        Assert.True(result.Succeeded);
        Assert.Equal(ErrorCode.None, result.ErrorCode);
        Assert.Single(result.CreatedBackups);
        Assert.True(restorePoint.Called);
        Assert.Contains("/export-driver oem23.inf", runner.LastArguments);

        BackupRecord? saved = await _repository.GetLatestBackupForDeviceAsync("PCI\\DEV1");
        Assert.NotNull(saved);
        Assert.Equal("oem23.inf", saved!.InfName);
        Assert.Equal(outDir, saved.BackupDirectory);
    }

    [Fact]
    public async Task BackupDeviceAsync_WhenPnpUtilFails_ReturnsFailureWithoutPersisting()
    {
        var runner = new RecordingProcessRunner(new ProcessExecutionResult(1, "", "Access denied"));
        var service = new PnpUtilBackupService(runner, _repository, new FakeRestorePointService());

        var item = new DeviceInventoryItem(
            new Device("PCI\\DEV2", "Audio", "Realtek", "MEDIA", ["PCI\\DEV2"], [], DeviceStatus.Ok, 0),
            new InstalledDriver("1.0", null, "Realtek", "oem51.inf", true));

        BackupExecutionResult result = await service.BackupDeviceAsync(item, Path.Combine(_tempDir, "fail"), false);

        Assert.False(result.Succeeded);
        Assert.Equal(ErrorCode.BackupExportFailed, result.ErrorCode);
        Assert.Empty(result.CreatedBackups);
        Assert.Null(await _repository.GetLatestBackupForDeviceAsync("PCI\\DEV2"));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class RecordingProcessRunner(ProcessExecutionResult result) : IProcessRunner
    {
        public string LastArguments { get; private set; } = string.Empty;

        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            LastArguments = arguments;
            return Task.FromResult(result);
        }
    }

    private sealed class FakeRestorePointService : IRestorePointService
    {
        public bool Called { get; private set; }

        public Task<RestorePointResult> CreateRestorePointAsync(
            string description,
            CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.FromResult(new RestorePointResult(RestorePointOutcome.Created, "OK"));
        }
    }
}
