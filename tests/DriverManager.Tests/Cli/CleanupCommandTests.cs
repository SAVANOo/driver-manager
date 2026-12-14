using DriverManager.Cli.Commands;
using DriverManager.Core.Retention;

namespace DriverManager.Tests.Cli;

public sealed class CleanupCommandTests
{
    [Fact]
    public async Task Cleanup_UsesDefaultsWhenOverridesAreOmitted()
    {
        var service = new FakeRetentionCleanupService();
        var defaults = new RetentionPolicy(30, 30, 200);

        int exitCode = await CleanupCommand.RunAsync([], service, defaults);

        Assert.Equal(0, exitCode);
        Assert.NotNull(service.ReceivedPolicy);
        Assert.Equal(30, service.ReceivedPolicy!.CacheRetentionDays);
        Assert.Equal(30, service.ReceivedPolicy.TemporaryDownloadRetentionDays);
        Assert.Equal(200, service.ReceivedPolicy.MaxBackups);
    }

    [Fact]
    public async Task Cleanup_AppliesFlagOverrides()
    {
        var service = new FakeRetentionCleanupService();
        var defaults = new RetentionPolicy(30, 30, 200);

        int exitCode = await CleanupCommand.RunAsync(
            ["--cache-days", "7", "--download-days", "14", "--max-backups", "50"],
            service,
            defaults);

        Assert.Equal(0, exitCode);
        Assert.NotNull(service.ReceivedPolicy);
        Assert.Equal(7, service.ReceivedPolicy!.CacheRetentionDays);
        Assert.Equal(14, service.ReceivedPolicy.TemporaryDownloadRetentionDays);
        Assert.Equal(50, service.ReceivedPolicy.MaxBackups);
    }

    [Fact]
    public async Task Cleanup_WithInvalidOverride_ReturnsOneAndDoesNotRun()
    {
        var service = new FakeRetentionCleanupService();

        int exitCode = await CleanupCommand.RunAsync(["--cache-days", "0"], service, new RetentionPolicy());

        Assert.Equal(1, exitCode);
        Assert.Equal(0, service.Calls);
    }

    [Fact]
    public async Task Cleanup_WithErrors_ReturnsOne()
    {
        var service = new FakeRetentionCleanupService
        {
            Result = new RetentionCleanupResult(
                0, [], 0, [], [], 0, [], ["arquivo bloqueado"])
        };

        int exitCode = await CleanupCommand.RunAsync([], service, new RetentionPolicy());

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Help_ReturnsZero()
    {
        var service = new FakeRetentionCleanupService();

        int exitCode = await CleanupCommand.RunAsync(["--help"], service, new RetentionPolicy());

        Assert.Equal(0, exitCode);
        Assert.Equal(0, service.Calls);
    }

    private sealed class FakeRetentionCleanupService : IRetentionCleanupService
    {
        public int Calls { get; private set; }

        public RetentionPolicy? ReceivedPolicy { get; private set; }

        public RetentionCleanupResult Result { get; init; } = new(0, [], 0, [], [], 0, [], []);

        public Task<RetentionCleanupResult> CleanupAsync(
            RetentionPolicy policy,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            ReceivedPolicy = policy;
            return Task.FromResult(Result);
        }
    }
}
