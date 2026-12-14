using DriverManager.Core.Composition;
using DriverManager.Core.Hardware;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;
using DriverManager.Core.Settings;
using DriverManager.Desktop.Infrastructure;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Desktop;

public sealed class StartupPerformanceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-startup-{Guid.NewGuid():N}");

    public StartupPerformanceTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void StartupBudget_IsStrictlyBelowOnePointFiveSeconds()
    {
        Assert.Equal(1500, StartupBudget.InteractiveBudgetMilliseconds);
        Assert.True(StartupBudget.IsWithinInteractiveBudget(TimeSpan.FromMilliseconds(1499)));
        Assert.False(StartupBudget.IsWithinInteractiveBudget(TimeSpan.FromMilliseconds(1500)));
        Assert.False(StartupBudget.IsWithinInteractiveBudget(TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public void MainWindow_DefersInitializationUntilAfterWindowIsInteractive()
    {
        string codeBehind = File.ReadAllText(DesktopFile("MainWindow.xaml.cs"));

        Assert.Contains("Loaded += (_, _) => _ = RunSafeAsync(StartStartupAsync, \"ui.startup\");", codeBehind, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.Yield(DispatcherPriority.Render)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("_vm.StartBackgroundScan()", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("Loaded += async (_, _) => await _vm.InitializeAsync();", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void MainViewModel_OffloadsSqliteAndStartsAutoScanInBackground()
    {
        string vm = File.ReadAllText(DesktopFile("ViewModels", "MainViewModel.cs"));
        string app = File.ReadAllText(DesktopFile("App.xaml.cs"));

        Assert.Contains("await Task.Run(() => _services.Repository.InitializeAsync());", vm, StringComparison.Ordinal);
        Assert.Contains("() => _services.Repository.GetHistoryAsync(50)", vm, StringComparison.Ordinal);
        Assert.Contains("() => _services.Repository.GetIgnoredAsync()", vm, StringComparison.Ordinal);
        Assert.Contains("BackgroundScanTask = _settings.AutoScanOnStartup", vm, StringComparison.Ordinal);
        Assert.Contains("? RunScanAsync(_settings.RankingPolicy)", vm, StringComparison.Ordinal);
        Assert.Contains("StartupBudget.IsWithinInteractiveBudget", app, StringComparison.Ordinal);
        Assert.Contains("\"desktop.ready\"", app, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InitializeAsync_ReturnsBeforeBackgroundAutoScanCompletes()
    {
        var scanner = new PendingScanner();
        var repository = new SqliteStateRepository(Path.Combine(_tempDir, "startup.db"));
        using AppServiceGraph services = AppServiceGraph.Create(scanner, repository);
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(AutoScanOnStartup: true),
            action => action());

        Task initialize = vm.InitializeAsync();

        await initialize.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(vm.IsScanning);
        Assert.False(vm.BackgroundScanTask.IsCompleted);

        vm.CancelScan();
        await vm.BackgroundScanTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(vm.IsScanning);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static string DesktopFile(params string[] relativeParts)
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                string path = Path.Combine(current.FullName, "src", "DriverManager.Desktop");
                foreach (string part in relativeParts)
                {
                    path = Path.Combine(path, part);
                }

                return path;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }

    private sealed class PendingScanner : IHardwareScanner
    {
        private readonly TaskCompletionSource<IReadOnlyList<DeviceInventoryItem>> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<DeviceInventoryItem>> ScanAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.Register(() => _completion.TrySetCanceled(cancellationToken));
            return _completion.Task;
        }
    }

    private sealed class FakeStartupManager : DriverManager.Core.System.IStartupManager
    {
        public bool Enabled { get; private set; }
        public bool IsEnabled() => Enabled;
        public void SetEnabled(bool enabled, string? arguments = null) => Enabled = enabled;
    }
}
