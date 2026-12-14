using DriverManager.Core.Diagnostics;
using DriverManager.Core.Observability;

namespace DriverManager.Tests.Diagnostics;

public sealed class SafeExecuteTests
{
    [Fact]
    public async Task RunAsync_WhenActionThrows_LogsSafeMessageWithoutCrashing()
    {
        var logger = new RecordingLogger();
        string? shownMessage = null;
        var exception = new InvalidOperationException(@"Falha em C:\Users\alguem\state.db");

        await SafeExecute.RunAsync(
            () => Task.FromException(exception),
            logger,
            "ui.apply",
            message => shownMessage = message);

        AppLogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("ui.apply", entry.Operation);
        Assert.Equal("System.InvalidOperationException", entry.ExceptionType);
        Assert.NotNull(shownMessage);
        Assert.DoesNotContain("C:\\Users", shownMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(UserErrorMapper.LogHint, shownMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenActionSucceeds_DoesNotLogOrCallErrorCallback()
    {
        var logger = new RecordingLogger();
        int errorCalls = 0;
        bool executed = false;

        await SafeExecute.RunAsync(
            () =>
            {
                executed = true;
                return Task.CompletedTask;
            },
            logger,
            "ui.scan",
            _ => errorCalls++);

        Assert.True(executed);
        Assert.Empty(logger.Entries);
        Assert.Equal(0, errorCalls);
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
