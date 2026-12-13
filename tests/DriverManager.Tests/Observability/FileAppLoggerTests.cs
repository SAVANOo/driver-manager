using System.Globalization;
using System.Text.Json;
using DriverManager.Core.Observability;

namespace DriverManager.Tests.Observability;

public sealed class FileAppLoggerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "dm-log-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Log_WritesSingleJsonLineWithFields()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
        using var logger = new FileAppLogger(_directory, LogLevel.Information, 14, time);

        logger.Log(
            LogLevel.Information,
            "scan",
            "verificação concluída",
            new Dictionary<string, object?> { ["devices"] = 42, ["durationMs"] = 1234 });

        string file = Path.Combine(_directory, "driver-manager-20260601.log");
        Assert.True(File.Exists(file));

        string[] lines = File.ReadAllLines(file);
        Assert.Single(lines);

        using JsonDocument doc = JsonDocument.Parse(lines[0]);
        Assert.Equal("Information", doc.RootElement.GetProperty("Level").GetString());
        Assert.Equal("scan", doc.RootElement.GetProperty("Operation").GetString());
        Assert.Equal("verificação concluída", doc.RootElement.GetProperty("Message").GetString());
        Assert.Equal(42, doc.RootElement.GetProperty("Data").GetProperty("devices").GetInt32());
        Assert.Equal(1234, doc.RootElement.GetProperty("Data").GetProperty("durationMs").GetInt32());
    }

    [Fact]
    public void Log_BelowMinimumLevel_IsIgnored()
    {
        using var logger = new FileAppLogger(_directory, LogLevel.Warning);

        logger.Log(LogLevel.Debug, "scan", "debug");
        logger.Log(LogLevel.Information, "scan", "info");

        Assert.Empty(Directory.EnumerateFiles(_directory, "driver-manager-*.log"));
    }

    [Fact]
    public void Log_CapturesExceptionMetadataWithoutStackTrace()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
        using var logger = new FileAppLogger(_directory, LogLevel.Debug, 14, time);

        logger.Log(LogLevel.Error, "install", "falhou", exception: new InvalidOperationException("assinatura inválida"));

        string line = Assert.Single(File.ReadAllLines(Path.Combine(_directory, "driver-manager-20260601.log")));
        using JsonDocument doc = JsonDocument.Parse(line);
        Assert.Equal("System.InvalidOperationException", doc.RootElement.GetProperty("ExceptionType").GetString());
        Assert.Equal("assinatura inválida", doc.RootElement.GetProperty("ExceptionMessage").GetString());
    }

    [Fact]
    public void Constructor_PrunesFilesOlderThanRetention()
    {
        Directory.CreateDirectory(_directory);
        string oldFile = Path.Combine(_directory, "driver-manager-20260101.log");
        string recentFile = Path.Combine(_directory, "driver-manager-20260601.log");
        File.WriteAllText(oldFile, "{}\n");
        File.WriteAllText(recentFile, "{}\n");

        var time = new FixedTimeProvider(new DateTimeOffset(2026, 6, 2, 0, 0, 0, TimeSpan.Zero));
        using var logger = new FileAppLogger(_directory, LogLevel.Information, retentionDays: 14, time);

        Assert.False(File.Exists(oldFile));
        Assert.True(File.Exists(recentFile));
    }

    [Fact]
    public void Log_RotatesFilePerDay()
    {
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 6, 1, 23, 59, 0, TimeSpan.Zero));
        using var logger = new FileAppLogger(_directory, LogLevel.Information, 14, time);

        logger.Log(LogLevel.Information, "scan", "dia 1");
        time.Now = new DateTimeOffset(2026, 6, 2, 0, 1, 0, TimeSpan.Zero);
        logger.Log(LogLevel.Information, "scan", "dia 2");

        Assert.True(File.Exists(Path.Combine(_directory, "driver-manager-20260601.log")));
        Assert.True(File.Exists(Path.Combine(_directory, "driver-manager-20260602.log")));
    }

    [Fact]
    public void AppLog_DefaultsToNullLogger_AndHelpersForward()
    {
        Assert.Same(NullAppLogger.Instance, AppLog.Current);

        var recorder = new RecordingLogger();
        AppLog.Current = recorder;
        try
        {
            AppLog.Warn("scan", "lento", new Dictionary<string, object?> { ["ms"] = 900 });
            AppLog.Error("install", "falhou", new InvalidOperationException("x"));

            Assert.Equal(2, recorder.Entries.Count);
            Assert.Equal(LogLevel.Warning, recorder.Entries[0].Level);
            Assert.Equal(LogLevel.Error, recorder.Entries[1].Level);
        }
        finally
        {
            AppLog.Current = NullAppLogger.Instance;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override string ToString() => Now.ToString("O", CultureInfo.InvariantCulture);
    }

    private sealed class RecordingLogger : IAppLogger
    {
        public List<AppLogEntry> Entries { get; } = [];

        public void Log(
            LogLevel level,
            string operation,
            string message,
            IReadOnlyDictionary<string, object?>? data = null,
            Exception? exception = null) =>
            Entries.Add(new AppLogEntry(DateTimeOffset.UtcNow, level, operation, message, data, exception?.GetType().FullName, exception?.Message));
    }
}
