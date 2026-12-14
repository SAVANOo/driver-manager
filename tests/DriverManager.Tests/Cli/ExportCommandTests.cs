using DriverManager.Cli.Commands;
using DriverManager.Core.Export;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Cli;

public sealed class ExportCommandTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"dm-cli-export-{Guid.NewGuid():N}");

    public ExportCommandTests() => Directory.CreateDirectory(_tempRoot);

    [Fact]
    public async Task Inventory_WithExportCsv_WritesFilteredInventory()
    {
        var scanner = new FakeScanner(
        [
            new DeviceInventoryItem(
                new Device("DEV1", "GPU", "NVIDIA", "Display", ["PCI\\DEV1"], [], DeviceStatus.Ok, 0),
                null),
            new DeviceInventoryItem(
                new Device("DEV2", "Net", "Intel", "Net", ["PCI\\DEV2"], [], DeviceStatus.Ok, 0),
                null)
        ]);
        string path = Path.Combine(_tempRoot, "inventory.csv");

        int exitCode = await InventoryCommand.RunAsync(
            ["--class", "Display", "--export", "csv", "--out", path],
            scanner,
            new ExportService());

        Assert.Equal(0, exitCode);
        string text = await File.ReadAllTextAsync(path);
        Assert.Contains("GPU", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Net", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Inventory_WithInvalidExportFormat_ReturnsOne()
    {
        int exitCode = await InventoryCommand.RunAsync(
            ["--export", "xml"],
            new FakeScanner([]),
            new ExportService());

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task History_WithExportJson_WritesHistory()
    {
        string databasePath = Path.Combine(_tempRoot, "state.db");
        var repository = new SqliteStateRepository(databasePath);
        await repository.InitializeAsync();
        await repository.AddHistoryAsync(new UpdateHistoryEntry(
            0,
            "PCI\\DEV1",
            "GPU",
            "1.0",
            "2.0",
            null,
            DateTimeOffset.UtcNow,
            OperationStatus.Success,
            false,
            null));
        string path = Path.Combine(_tempRoot, "history.json");

        int exitCode = await HistoryCommand.RunAsync(
            ["--export", "json", "--out", path],
            repository,
            new ExportService());

        Assert.Equal(0, exitCode);
        Assert.True(File.Exists(path));
        using var document = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(path));
        Assert.Single(document.RootElement.EnumerateArray());
    }

    [Fact]
    public async Task History_WithInvalidExportFormat_ReturnsOne()
    {
        string databasePath = Path.Combine(_tempRoot, "state-invalid.db");
        var repository = new SqliteStateRepository(databasePath);

        int exitCode = await HistoryCommand.RunAsync(
            ["--export", "txt"],
            repository,
            new ExportService());

        Assert.Equal(1, exitCode);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class FakeScanner(IReadOnlyList<DeviceInventoryItem> items) : IHardwareScanner
    {
        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(items);
    }
}
