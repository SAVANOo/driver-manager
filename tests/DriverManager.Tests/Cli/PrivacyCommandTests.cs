using DriverManager.Cli.Commands;
using DriverManager.Core.Privacy;

namespace DriverManager.Tests.Cli;

public sealed class PrivacyCommandTests
{
    [Fact]
    public async Task Export_WithOutPath_PassesPathAndReturnsZero()
    {
        var service = new FakePrivacyService();

        int exitCode = await PrivacyCommand.RunAsync(["export", "--out", "C:\\tmp\\privacy.json"], service);

        Assert.Equal(0, exitCode);
        Assert.Equal("C:\\tmp\\privacy.json", service.ExportPath);
    }

    [Fact]
    public async Task Erase_WithoutIncludeBackups_CallsEraseFalse()
    {
        var service = new FakePrivacyService();

        int exitCode = await PrivacyCommand.RunAsync(["erase"], service);

        Assert.Equal(0, exitCode);
        Assert.False(service.IncludeBackups);
        Assert.Equal(1, service.EraseCalls);
    }

    [Fact]
    public async Task Erase_WithIncludeBackups_CallsEraseTrue()
    {
        var service = new FakePrivacyService();

        int exitCode = await PrivacyCommand.RunAsync(["erase", "--include-backups"], service);

        Assert.Equal(0, exitCode);
        Assert.True(service.IncludeBackups);
    }

    [Fact]
    public async Task Erase_WithErrors_ReturnsOne()
    {
        var service = new FakePrivacyService
        {
            Result = new PrivacyEraseResult(false, 1, 0, 0, ["arquivo bloqueado"])
        };

        int exitCode = await PrivacyCommand.RunAsync(["erase"], service);

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task InvalidSubcommand_ReturnsOne()
    {
        int exitCode = await PrivacyCommand.RunAsync(["nuke"], new FakePrivacyService());

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task Help_ReturnsZero()
    {
        int exitCode = await PrivacyCommand.RunAsync(["--help"], new FakePrivacyService());

        Assert.Equal(0, exitCode);
    }

    private sealed class FakePrivacyService : IPrivacyService
    {
        public string? ExportPath { get; private set; }

        public int EraseCalls { get; private set; }

        public bool IncludeBackups { get; private set; }

        public PrivacyEraseResult Result { get; init; } = new(true, 1, 1, 0, []);

        public Task<string> ExportAsync(string? outputPath = null, CancellationToken cancellationToken = default)
        {
            ExportPath = outputPath;
            return Task.FromResult(outputPath ?? "privacy.json");
        }

        public Task<PrivacyEraseResult> EraseAsync(bool includeBackups, CancellationToken cancellationToken = default)
        {
            EraseCalls++;
            IncludeBackups = includeBackups;
            return Task.FromResult(Result);
        }
    }
}
