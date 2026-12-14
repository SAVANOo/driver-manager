using DriverManager.Core.Composition;
using DriverManager.Core.Settings;
using DriverManager.Core.System;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Scheduling;

public sealed class ScheduledScanTaskTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-sched-{Guid.NewGuid():N}");

    public ScheduledScanTaskTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void BuildActionCommand_QuotesExecutableAndAddsScheduledScanSwitch()
    {
        string action = ScheduledScanTask.BuildActionCommand(@"C:\Program Files\Driver Manager\DriverManager.exe");

        Assert.Equal("\"C:\\Program Files\\Driver Manager\\DriverManager.exe\" --scheduled-scan", action);
    }

    [Fact]
    public void BuildActionCommand_RejectsEmptyOrQuotedPath()
    {
        Assert.Throws<ArgumentException>(() => ScheduledScanTask.BuildActionCommand("  "));
        Assert.Throws<ArgumentException>(() => ScheduledScanTask.BuildActionCommand("C:\\bad\"path.exe"));
    }

    [Fact]
    public void BuildCreateArguments_GeneratesWeeklyOptInTaskCommand()
    {
        string arguments = ScheduledScanTask.BuildCreateArguments(@"C:\Apps\DriverManager.exe");

        Assert.Equal(
            "/Create /TN \"DriverManager-ScheduledScan\" /TR \"\\\"C:\\Apps\\DriverManager.exe\\\" --scheduled-scan\" /SC WEEKLY /D SUN /ST 10:00 /F",
            arguments);
        Assert.Contains("/SC WEEKLY", arguments, StringComparison.Ordinal);
        Assert.Contains("/D SUN", arguments, StringComparison.Ordinal);
        Assert.Contains("/ST 10:00", arguments, StringComparison.Ordinal);
        Assert.DoesNotContain("/RL HIGHEST", arguments, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildDeleteAndQueryArguments_TargetFixedTaskName()
    {
        Assert.Equal(
            "/Delete /TN \"DriverManager-ScheduledScan\" /F",
            ScheduledScanTask.BuildDeleteArguments());
        Assert.Equal(
            "/Query /TN \"DriverManager-ScheduledScan\"",
            ScheduledScanTask.BuildQueryArguments());
    }

    [Fact]
    public async Task Manager_SetEnabledAsync_CreatesAndRemovesTaskThroughProcessRunner()
    {
        var runner = new RecordingProcessRunner();
        var manager = new WindowsTaskSchedulerScanManager(runner);

        await manager.SetEnabledAsync(true, @"C:\Apps\DriverManager.exe");
        Assert.Equal("schtasks.exe", runner.LastFileName);
        Assert.Equal(ScheduledScanTask.BuildCreateArguments(@"C:\Apps\DriverManager.exe"), runner.LastArguments);

        await manager.SetEnabledAsync(false);
        Assert.Equal(ScheduledScanTask.BuildDeleteArguments(), runner.LastArguments);
        Assert.Equal(2, runner.Calls);
    }

    [Fact]
    public async Task Manager_SetEnabledAsync_WhenSchtasksFails_ThrowsWithExitCode()
    {
        var runner = new RecordingProcessRunner { ExitCode = 5, StandardError = "Acesso negado" };
        var manager = new WindowsTaskSchedulerScanManager(runner);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => manager.SetEnabledAsync(true, @"C:\Apps\DriverManager.exe"));

        Assert.Contains("DriverManager-ScheduledScan", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Acesso negado", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Manager_IsEnabled_ReturnsWhetherQuerySucceeds()
    {
        var runner = new RecordingProcessRunner { ExitCode = 0 };
        var manager = new WindowsTaskSchedulerScanManager(runner);
        Assert.True(manager.IsEnabled());

        runner.ExitCode = 1;
        Assert.False(manager.IsEnabled());
    }

    [Fact]
    public async Task MainViewModel_SaveSettings_TogglesScheduledTaskAndPersistsOptIn()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var scheduled = new FakeScheduledScanManager();
        var store = new JsonSettingsStore(Path.Combine(_tempDir, "settings.json"));
        var vm = new MainViewModel(
            services,
            store,
            new FakeStartupManager(),
            new AppSettings(),
            action => action(),
            scheduledScanManager: scheduled);

        await vm.SaveSettingsFromUiAsync(
            startWithWindows: false,
            autoScan: true,
            autoBackup: true,
            includeOptional: false,
            onlineWua: false,
            includeCatalog: false,
            scheduledScan: true);

        Assert.True(vm.Settings.ScheduledScanEnabled);
        Assert.True(scheduled.Enabled);
        Assert.Equal(1, scheduled.Calls);
        AppSettings saved = await store.LoadAsync();
        Assert.True(saved.ScheduledScanEnabled);

        await vm.SaveSettingsAsync(vm.Settings with { ScheduledScanEnabled = false });
        Assert.False(scheduled.Enabled);
        Assert.Equal(2, scheduled.Calls);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class RecordingProcessRunner : IProcessRunner
    {
        public int ExitCode { get; set; }
        public string StandardError { get; set; } = string.Empty;
        public int Calls { get; private set; }
        public string LastFileName { get; private set; } = string.Empty;
        public string LastArguments { get; private set; } = string.Empty;

        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            LastFileName = fileName;
            LastArguments = arguments;
            return Task.FromResult(new ProcessExecutionResult(ExitCode, string.Empty, StandardError));
        }
    }

    private sealed class FakeStartupManager : IStartupManager
    {
        public bool IsEnabled() => false;
        public void SetEnabled(bool enabled, string? executablePath = null) { }
    }

    private sealed class FakeScheduledScanManager : IScheduledScanManager
    {
        public bool Enabled { get; private set; }
        public int Calls { get; private set; }
        public bool IsEnabled() => Enabled;

        public Task SetEnabledAsync(bool enabled, string? executablePath = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            Enabled = enabled;
            return Task.CompletedTask;
        }
    }
}
