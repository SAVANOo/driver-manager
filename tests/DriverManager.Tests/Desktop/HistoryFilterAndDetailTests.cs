using DriverManager.Core.Composition;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Presentation;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Desktop;

public sealed class HistoryFilterAndDetailTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-history-{Guid.NewGuid():N}");

    public HistoryFilterAndDetailTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void VisibleHistoryRows_FiltersByDeviceAndStatus()
    {
        IReadOnlyList<HistoryRow> rows =
        [
            HistoryRow.FromEntry(Entry(1, "GPU NVIDIA", @"PCI\VEN_10DE", OperationStatus.Success)),
            HistoryRow.FromEntry(Entry(2, "GPU NVIDIA", @"PCI\VEN_10DE", OperationStatus.Failed)),
            HistoryRow.FromEntry(Entry(3, "Áudio Realtek", @"PCI\VEN_10EC", OperationStatus.Failed))
        ];
        var state = new HistoryFilterState();

        state.DeviceSearch = "nvidia";
        Assert.Equal(2, state.VisibleHistoryRows(rows).Count);

        state.Status = OperationStatus.Failed;
        HistoryRow only = Assert.Single(state.VisibleHistoryRows(rows));
        Assert.Equal(2, only.Entry.Id);

        state.Status = null;
        state.DeviceSearch = "VEN_10EC";
        HistoryRow byId = Assert.Single(state.VisibleHistoryRows(rows));
        Assert.Equal(3, byId.Entry.Id);

        state.DeviceSearch = "nao-existe";
        Assert.Empty(state.VisibleHistoryRows(rows));
    }

    [Fact]
    public void HistoryDetail_ExposesNotesTimeStatusAndSafeBackupWithoutRawPath()
    {
        const string rawPath = @"C:\Users\alice\AppData\Local\DriverManager\backups\2026-01-02";
        UpdateHistoryEntry entry = Entry(7, "GPU NVIDIA", @"PCI\VEN_10DE", OperationStatus.RolledBack) with
        {
            BackupPath = rawPath,
            RollbackAvailable = true,
            Notes = "  rollback manual  "
        };

        HistoryDetail detail = HistoryDetail.FromEntry(entry);

        Assert.Equal("GPU NVIDIA", detail.DeviceName);
        Assert.Equal("Rollback", detail.StatusText);
        Assert.Contains("rollback manual", detail.NotesText, StringComparison.Ordinal);
        Assert.Equal("1.0 → 2.0", detail.VersionsText);
        Assert.Equal("Disponível", detail.RollbackText);
        Assert.Equal("Backup disponível (registro local)", detail.BackupText);
        Assert.DoesNotContain("alice", detail.BackupText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rawPath, detail.BackupText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\", detail.BackupText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("2026", detail.DateText, StringComparison.Ordinal);
    }

    [Fact]
    public void HistoryDetail_WithoutBackupOrNotes_UsesSafePlaceholders()
    {
        UpdateHistoryEntry entry = Entry(8, "Áudio", "USB\\VID_1", OperationStatus.Success);

        HistoryDetail detail = HistoryDetail.FromEntry(entry);

        Assert.Equal("Sucesso", detail.StatusText);
        Assert.Equal("Sem backup registrado", detail.BackupText);
        Assert.Equal("-", detail.NotesText);
        Assert.Equal("Indisponível", detail.RollbackText);
    }

    [Theory]
    [InlineData(OperationStatus.Success, "Sucesso")]
    [InlineData(OperationStatus.Failed, "Falha")]
    [InlineData(OperationStatus.RolledBack, "Rollback")]
    [InlineData(OperationStatus.DryRun, "Simulação")]
    public void HistoryRow_StatusText_IsLocalized(OperationStatus status, string expected)
    {
        HistoryRow row = HistoryRow.FromEntry(Entry(1, "GPU", "PCI\\DEV1", status));

        Assert.Equal(expected, row.StatusText);
    }

    [Fact]
    public async Task MainViewModel_HistoryFilterAndSelection_UseSafeDetail()
    {
        const string rawPath = @"C:\Users\alice\AppData\Local\DriverManager\backups\gpu";
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "history.db"));
        await repository.AddHistoryAsync(Entry(1, "GPU NVIDIA", @"PCI\VEN_10DE", OperationStatus.Failed) with
        {
            BackupPath = rawPath,
            Notes = "falha simulada"
        });
        await repository.AddHistoryAsync(Entry(2, "Áudio Realtek", @"PCI\VEN_10EC", OperationStatus.Success));

        using AppServiceGraph services = AppServiceGraph.Create(repository: repository);
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action());

        await vm.LoadHistoryAsync();
        Assert.Equal(2, vm.HistoryRows.Count);

        vm.SetHistoryFilter("nvidia", "Failed");
        HistoryRow filtered = Assert.Single(vm.HistoryRows);
        Assert.Equal("GPU NVIDIA", filtered.Entry.DeviceName);
        Assert.Equal(StateViewKind.None, vm.HistoryState.Kind);

        vm.SelectHistory(filtered);
        Assert.NotNull(vm.SelectedHistory);
        Assert.Equal("falha simulada", vm.SelectedHistory!.NotesText);
        Assert.Equal("Backup disponível (registro local)", vm.SelectedHistory.BackupText);
        Assert.DoesNotContain("alice", vm.SelectedHistory.BackupText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\", vm.SelectedHistory.BackupText, StringComparison.OrdinalIgnoreCase);

        vm.SetHistoryFilter("inexistente", string.Empty);
        Assert.Empty(vm.HistoryRows);
        Assert.True(vm.HistoryState.IsVisible);
        Assert.Equal("EmptyHistoryFilteredTitle", vm.HistoryState.Title);

        vm.SelectHistory(null);
        Assert.Null(vm.SelectedHistory);
    }

    private static UpdateHistoryEntry Entry(long id, string deviceName, string deviceId, OperationStatus status) =>
        new(
            Id: id,
            DeviceId: deviceId,
            DeviceName: deviceName,
            PreviousVersion: "1.0",
            NewVersion: "2.0",
            BackupPath: null,
            OperationDate: new DateTimeOffset(2026, 1, 2, 14, 30, 0, TimeSpan.FromHours(-3)),
            Status: status,
            RollbackAvailable: false,
            Notes: null);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool IsEnabled() => false;

        public void SetEnabled(bool enabled, string? executablePath = null)
        {
        }
    }
}
