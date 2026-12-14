using DriverManager.Core.Catalog;
using DriverManager.Core.Composition;
using DriverManager.Core.Presentation;
using DriverManager.Core.Settings;
using DriverManager.Desktop.ViewModels;

namespace DriverManager.Tests.Desktop;

public sealed class ProviderDiagnosticTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-diag-{Guid.NewGuid():N}");

    public ProviderDiagnosticTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void FromTimings_WithoutScan_ListsKnownProvidersAsNotExecuted()
    {
        IReadOnlyList<ProviderDiagnosticRow> rows = ProviderDiagnosticRow.FromTimings(null);

        Assert.Equal(3, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.False(row.Executed);
            Assert.False(row.Succeeded);
            Assert.Equal("n/a", row.DurationText);
            Assert.Equal("Não executado", row.StatusText);
            Assert.Equal("-", row.LastErrorText);
        });
        Assert.Contains(rows, row => row.Provider == "wua");
        Assert.Contains(rows, row => row.Provider == "catalog");
        Assert.Contains(rows, row => row.Provider == "winget");
    }

    [Fact]
    public void FromTimings_MapsProviderDurationStatusAndLastError()
    {
        var timings = new ScanTimings(
            HardwareMs: 120,
            Providers:
            [
                new ProviderScanTiming("wua", 45, Succeeded: true),
                new ProviderScanTiming("catalog", 230, Succeeded: false, LastError: "TimeoutException: catálogo lento"),
                new ProviderScanTiming("winget", 60, Succeeded: true)
            ],
            TotalMs: 415);

        IReadOnlyList<ProviderDiagnosticRow> rows = ProviderDiagnosticRow.FromTimings(timings);

        ProviderDiagnosticRow wua = Assert.Single(rows, row => row.Provider == "wua");
        Assert.Equal("45 ms", wua.DurationText);
        Assert.Equal("OK", wua.StatusText);
        Assert.Equal("-", wua.LastErrorText);
        Assert.True(wua.Succeeded);
        Assert.True(wua.Executed);

        ProviderDiagnosticRow catalog = Assert.Single(rows, row => row.Provider == "catalog");
        Assert.Equal("230 ms", catalog.DurationText);
        Assert.Equal("Falha", catalog.StatusText);
        Assert.Equal("TimeoutException: catálogo lento", catalog.LastErrorText);
        Assert.False(catalog.Succeeded);
        Assert.True(catalog.Executed);
    }

    [Fact]
    public void MainViewModel_ExposesDiagnosticsFromPerf02Timings()
    {
        using AppServiceGraph services = AppServiceGraph.Create();
        var vm = new MainViewModel(
            services,
            new JsonSettingsStore(Path.Combine(_tempDir, "settings.json")),
            new FakeStartupManager(),
            new AppSettings(),
            action => action());
        vm.InitializeUiState();

        Assert.Equal(3, vm.DiagnosticsRows.Count);
        Assert.Equal("DiagnosticsNoScan", vm.DiagnosticsSummary);

        var timings = new ScanTimings(
            HardwareMs: 88,
            Providers:
            [
                new ProviderScanTiming("wua", 12, Succeeded: true),
                new ProviderScanTiming("catalog", 34, Succeeded: false, LastError: "HttpRequestException: rede indisponível")
            ],
            TotalMs: 140);

        vm.ApplyDiagnosticTimings(timings);

        ProviderDiagnosticRow catalog = Assert.Single(vm.DiagnosticsRows, row => row.Provider == "catalog");
        Assert.Equal("Falha", catalog.StatusText);
        Assert.Contains("rede indisponível", catalog.LastErrorText, StringComparison.Ordinal);
        Assert.Equal("DiagnosticsSummary", vm.DiagnosticsSummary);
    }

    [Fact]
    public void MainWindow_WiresDiagnosticsNavigationAndView()
    {
        string root = FindRepositoryRoot();
        string xaml = File.ReadAllText(Path.Combine(root, "src", "DriverManager.Desktop", "MainWindow.xaml"));
        string form = File.ReadAllText(Path.Combine(root, "src", "DriverManager.Desktop", "MainWindow.Form.cs"));

        Assert.Contains("x:Name=\"NavDiagnostics\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ViewDiagnostics\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ItemsSource=\"{Binding DiagnosticsRows}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding ProviderLabel}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding DurationText}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding StatusText}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding LastErrorText}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ViewDiagnostics.Visibility", form, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (DriverManager.sln).");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class FakeStartupManager : DriverManager.Core.System.IStartupManager
    {
        public bool Enabled { get; private set; }

        public bool IsEnabled() => Enabled;

        public void SetEnabled(bool enabled, string? executablePath = null) => Enabled = enabled;
    }
}
