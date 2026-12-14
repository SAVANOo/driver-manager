using System.Text.Json;
using DriverManager.Core.Models;
using DriverManager.Core.Observability;
using DriverManager.Core.Persistence;
using DriverManager.Core.Settings;

namespace DriverManager.Tests.Observability;

public sealed class OperationAuditTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "dm-audit-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Diretório temporário será limpo pelo sistema.
        }
    }

    [Fact]
    public void Record_AppendsJsonLineWithRequiredFields()
    {
        using var logger = new FileOperationAuditLogger(_directory);
        var timestamp = new DateTimeOffset(2026, 7, 1, 10, 30, 0, TimeSpan.Zero);

        logger.Record(new OperationAuditEntry(
            timestamp,
            "corr-001",
            "install.candidate",
            "success",
            OperationAudit.GetVersion(),
            new Dictionary<string, object?> { ["historyId"] = 7, ["rebootRequired"] = false }));

        string path = Path.Combine(_directory, FileOperationAuditLogger.FileName);
        string line = Assert.Single(File.ReadAllLines(path));
        using JsonDocument doc = JsonDocument.Parse(line);
        JsonElement root = doc.RootElement;

        Assert.Equal("corr-001", root.GetProperty("correlationId").GetString());
        Assert.Equal("install.candidate", root.GetProperty("operation").GetString());
        Assert.Equal("success", root.GetProperty("result").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version").GetString()));
        Assert.Equal(timestamp, root.GetProperty("timestamp").GetDateTimeOffset());
        Assert.Equal(7, root.GetProperty("data").GetProperty("historyId").GetInt32());
        Assert.False(root.GetProperty("data").GetProperty("rebootRequired").GetBoolean());
    }

    [Fact]
    public void Record_IsAppendOnly_PreservesExistingLines()
    {
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, FileOperationAuditLogger.FileName);
        File.WriteAllText(path, "{\"legacy\":true}\n");

        using var logger = new FileOperationAuditLogger(_directory);
        logger.Record(new OperationAuditEntry(DateTimeOffset.UtcNow, "c1", "settings.save", "success", "0.5.0", null));
        logger.Record(new OperationAuditEntry(DateTimeOffset.UtcNow, "c2", "ignore.add", "success", "0.5.0", null));

        string[] lines = File.ReadAllLines(path);
        Assert.Equal(3, lines.Length);
        Assert.Contains("legacy", lines[0], StringComparison.Ordinal);
        Assert.Contains("\"operation\":\"settings.save\"", lines[1], StringComparison.Ordinal);
        Assert.Contains("\"operation\":\"ignore.add\"", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void Record_RedactsSecretsAndSensitivePaths()
    {
        using var logger = new FileOperationAuditLogger(_directory);
        string sensitivePath = @"C:\Users\Maria\AppData\Local\DriverManager\backups\secret-backup";
        var data = new Dictionary<string, object?>
        {
            ["backupPath"] = sensitivePath,
            ["apiToken"] = "sk-live-super-secret",
            ["password"] = "P@ssw0rd",
            ["nested"] = new Dictionary<string, object?>
            {
                ["refresh_token"] = "nested-secret",
                ["outputDirectory"] = @"C:\Users\Maria\Downloads\private"
            },
            ["deviceId"] = @"PCI\VEN_10DE&DEV_28E1"
        };

        logger.Record(new OperationAuditEntry(
            DateTimeOffset.UtcNow,
            "corr-redact",
            "backup.device",
            "success",
            OperationAudit.GetVersion(),
            data));

        string raw = File.ReadAllText(Path.Combine(_directory, FileOperationAuditLogger.FileName));
        Assert.DoesNotContain("sk-live-super-secret", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("P@ssw0rd", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("nested-secret", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\\\Users\\\\Maria", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AppData", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("private", raw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("[REDACTED]", raw, StringComparison.Ordinal);

        using JsonDocument doc = JsonDocument.Parse(Assert.Single(File.ReadAllLines(Path.Combine(_directory, FileOperationAuditLogger.FileName))));
        Assert.Equal(@"PCI\VEN_10DE&DEV_28E1", doc.RootElement.GetProperty("data").GetProperty("deviceId").GetString());
        Assert.Equal("[REDACTED]", doc.RootElement.GetProperty("data").GetProperty("backupPath").GetString());
        Assert.Equal("[REDACTED]", doc.RootElement.GetProperty("data").GetProperty("apiToken").GetString());
        Assert.Equal("[REDACTED]", doc.RootElement.GetProperty("data").GetProperty("password").GetString());
        Assert.Equal("[REDACTED]", doc.RootElement.GetProperty("data").GetProperty("nested").GetProperty("refresh_token").GetString());
    }

    [Fact]
    public async Task RepositoryAndSettingsWriteOperations_AreAuditedWithCorrelation()
    {
        var recorder = new RecordingAuditLogger();
        IOperationAuditLogger previous = OperationAudit.Current;
        OperationAudit.Current = recorder;
        OperationAudit.BeginCorrelation("corr-integration");
        try
        {
            string dbDirectory = Path.Combine(_directory, "db");
            Directory.CreateDirectory(dbDirectory);
            var repository = new SqliteStateRepository(Path.Combine(dbDirectory, "state.db"));
            var now = DateTimeOffset.UtcNow;

            long historyId = await repository.AddHistoryAsync(new UpdateHistoryEntry(
                0,
                @"PCI\VEN_10DE&DEV_28E1",
                "GPU",
                "1.0.0",
                "1.0.1",
                @"C:\Users\Maria\backups\gpu",
                now,
                OperationStatus.Success,
                true,
                "install notes"));
            await repository.UpdateHistoryStatusAsync(historyId, OperationStatus.RolledBack, false, "rollback");
            await repository.AddIgnoreAsync(@"PCI\\VEN_10DE&DEV_28E1", "reason");
            await repository.RemoveIgnoreAsync(@"PCI\\VEN_10DE&DEV_28E1");
            await repository.AddBackupAsync(new BackupRecord(
                0,
                "DEV1",
                "GPU",
                "oem1.inf",
                "1.0.0",
                @"C:\Users\Maria\backups\gpu",
                now));
            await repository.SetCacheAsync(new CatalogCacheEntry(
                "catalog:DEV1",
                "MicrosoftUpdateCatalog",
                "[]",
                now,
                now.AddHours(1)));

            string settingsPath = Path.Combine(_directory, "settings.json");
            await new JsonSettingsStore(settingsPath).SaveAsync(new AppSettings { Theme = "dark" });

            string[] expectedOperations =
            [
                "history.add",
                "history.update",
                "ignore.add",
                "ignore.remove",
                "backup.record",
                "cache.set",
                "settings.save"
            ];

            OperationAuditEntry[] ownEntries = recorder.Entries
                .Where(e => e.CorrelationId == "corr-integration")
                .ToArray();

            foreach (string operation in expectedOperations)
            {
                OperationAuditEntry entry = Assert.Single(ownEntries, e => e.Operation == operation);
                Assert.Equal("corr-integration", entry.CorrelationId);
                Assert.False(string.IsNullOrWhiteSpace(entry.Result));
                Assert.False(string.IsNullOrWhiteSpace(entry.Version));
            }

            Assert.All(ownEntries, entry =>
            {
                Assert.Equal("corr-integration", entry.CorrelationId);
                Assert.False(string.IsNullOrWhiteSpace(entry.Operation));
                Assert.False(string.IsNullOrWhiteSpace(entry.Result));
                Assert.False(string.IsNullOrWhiteSpace(entry.Version));
            });
        }
        finally
        {
            OperationAudit.Current = previous;
            OperationAudit.ClearCorrelation();
        }
    }

    private sealed class RecordingAuditLogger : IOperationAuditLogger
    {
        private readonly object _gate = new();
        private readonly List<OperationAuditEntry> _entries = [];

        public IReadOnlyList<OperationAuditEntry> Entries
        {
            get
            {
                lock (_gate)
                {
                    return [.. _entries];
                }
            }
        }

        public void Record(OperationAuditEntry entry)
        {
            lock (_gate)
            {
                _entries.Add(entry);
            }
        }
    }
}
