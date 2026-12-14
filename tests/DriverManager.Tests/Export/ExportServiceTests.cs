using System.Text;
using System.Text.Json;
using DriverManager.Core.Export;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Export;

public sealed class ExportServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"dm-export-{Guid.NewGuid():N}");

    public ExportServiceTests() => Directory.CreateDirectory(_tempRoot);

    private static readonly Device InventoryDevice = new(
        "PCI\\VEN_10DE&DEV_1234",
        "GPU, \"Pro\"",
        "NVIDIA",
        "Display",
        ["PCI\\VEN_10DE&DEV_1234", "PCI\\VEN_10DE"],
        [],
        DeviceStatus.Ok,
        0);

    private static readonly DeviceInventoryItem[] Inventory =
    [
        new(
            InventoryDevice,
            new InstalledDriver("1.2.3", new DateOnly(2026, 1, 2), "NVIDIA", "nv.inf", true))
    ];

    private static readonly UpdateHistoryEntry[] History =
    [
        new(
            7,
            "PCI\\VEN_10DE&DEV_1234",
            "GPU, \"Pro\"",
            "1.0",
            "2.0",
            "C:\\backups\\gpu",
            new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            OperationStatus.Success,
            true,
            "nota com, vírgula\ne quebra")
    ];

    [Fact]
    public async Task ExportInventory_Csv_WritesValidEscapedFile()
    {
        var service = new ExportService();
        string path = Path.Combine(_tempRoot, "inventory.csv");

        string result = await service.ExportInventoryAsync(Inventory, ExportFormat.Csv, path);

        Assert.Equal(path, result);
        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        string text = Encoding.UTF8.GetString(bytes[3..]);
        List<string[]> rows = ParseCsv(text);
        Assert.Equal(2, rows.Count);
        Assert.Equal(11, rows[0].Length);
        Assert.Equal("DeviceName", rows[0][2]);
        Assert.Equal("GPU, \"Pro\"", rows[1][2]);
        Assert.Equal("PCI\\VEN_10DE&DEV_1234;PCI\\VEN_10DE", rows[1][5]);
        Assert.Equal("1.2.3", rows[1][6]);
        Assert.Equal("2026-01-02", rows[1][7]);
        Assert.Equal("true", rows[1][10]);
    }

    [Fact]
    public async Task ExportInventory_Json_WritesParseableFile()
    {
        var service = new ExportService();
        string path = Path.Combine(_tempRoot, "inventory.json");

        await service.ExportInventoryAsync(Inventory, ExportFormat.Json, path);

        using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        JsonElement item = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal("GPU, \"Pro\"", item.GetProperty("Device").GetProperty("Name").GetString());
        Assert.Equal("Ok", item.GetProperty("Device").GetProperty("Status").GetString());
        Assert.Equal("1.2.3", item.GetProperty("InstalledDriver").GetProperty("DriverVersion").GetString());
    }

    [Fact]
    public async Task ExportHistory_CsvAndJson_WritesValidFiles()
    {
        var service = new ExportService();
        string csvPath = Path.Combine(_tempRoot, "history.csv");
        string jsonPath = Path.Combine(_tempRoot, "history.json");

        await service.ExportHistoryAsync(History, ExportFormat.Csv, csvPath);
        await service.ExportHistoryAsync(History, ExportFormat.Json, jsonPath);

        List<string[]> rows = ParseCsv(await File.ReadAllTextAsync(csvPath, Encoding.UTF8));
        Assert.Equal(2, rows.Count);
        Assert.Equal("Id", rows[0][0]);
        Assert.Equal("7", rows[1][0]);
        Assert.Equal("2026-01-02T03:04:05.0000000+00:00", rows[1][1]);
        Assert.Equal("GPU, \"Pro\"", rows[1][3]);
        Assert.Equal("nota com, vírgula\ne quebra", rows[1][9]);

        using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(jsonPath));
        JsonElement entry = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal(7, entry.GetProperty("Id").GetInt64());
        Assert.Equal("Success", entry.GetProperty("Status").GetString());
        Assert.True(entry.GetProperty("RollbackAvailable").GetBoolean());
    }

    [Fact]
    public void GetDefaultExportPath_UsesDocumentsDriverManagerFolder()
    {
        DateTimeOffset now = new(2026, 5, 6, 7, 8, 9, TimeSpan.Zero);
        string root = Path.Combine(_tempRoot, "MyDocuments");

        string csv = ExportService.GetDefaultExportPath(ExportDataType.Inventory, ExportFormat.Csv, now, root);
        string json = ExportService.GetDefaultExportPath(ExportDataType.History, ExportFormat.Json, now, root);

        Assert.Equal(Path.Combine(root, "DriverManager", "inventory-20260506-070809.csv"), csv);
        Assert.Equal(Path.Combine(root, "DriverManager", "history-20260506-070809.json"), json);
    }

    [Fact]
    public void TryParseFormat_AcceptsCsvAndJsonOnly()
    {
        Assert.True(ExportService.TryParseFormat("CSV", out ExportFormat csv));
        Assert.Equal(ExportFormat.Csv, csv);
        Assert.True(ExportService.TryParseFormat("json", out ExportFormat json));
        Assert.Equal(ExportFormat.Json, json);
        Assert.False(ExportService.TryParseFormat("xml", out _));
    }

    [Fact]
    public async Task ExportInventory_WithoutOutputPath_WritesToDefaultAndCreatesDirectory()
    {
        var service = new ExportService();
        string path = Path.Combine(_tempRoot, "nested", "out.json");

        await service.ExportInventoryAsync(Inventory, ExportFormat.Json, path);

        Assert.True(File.Exists(path));
    }

    private static List<string[]> ParseCsv(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r')
            {
                continue;
            }
            else if (c == '\n')
            {
                row.Add(field.ToString());
                field.Clear();
                rows.Add([.. row]);
                row.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add([.. row]);
        }

        return rows;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
