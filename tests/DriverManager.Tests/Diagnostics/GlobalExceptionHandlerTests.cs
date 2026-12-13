using DriverManager.Core.Diagnostics;
using DriverManager.Core.Observability;

namespace DriverManager.Tests.Diagnostics;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public void Handle_LogsErrorAndReturnsSafeMessage()
    {
        var logger = new RecordingLogger();
        var exception = new InvalidOperationException(@"Falha em C:\Users\alguem\state.db");

        string message = GlobalExceptionHandler.Handle(exception, logger, "app.ui");

        AppLogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("app.ui", entry.Operation);
        Assert.Equal("System.InvalidOperationException", entry.ExceptionType);

        Assert.DoesNotContain("C:\\Users", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(UserErrorMapper.LogHint, message, StringComparison.Ordinal);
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
            Entries.Add(new AppLogEntry(
                DateTimeOffset.UtcNow,
                level,
                operation,
                message,
                data,
                exception?.GetType().FullName,
                exception?.Message));
    }
}
