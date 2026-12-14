using DriverManager.Core.Catalog;
using DriverManager.Core.Models;

namespace DriverManager.Tests.Catalog;

public sealed class ScanTimingsCollectorTests
{
    [Fact]
    public void Build_RecordsHardwareProvidersAndTotal()
    {
        var collector = new ScanTimingsCollector();

        collector.RecordHardware(TimeSpan.FromMilliseconds(120));
        collector.RecordProvider(ProviderSource.WindowsUpdate, TimeSpan.FromMilliseconds(45));
        collector.RecordProvider(
            ProviderSource.MicrosoftUpdateCatalog,
            TimeSpan.FromMilliseconds(230),
            succeeded: false,
            lastError: "TimeoutException: catálogo indisponível");
        collector.RecordProvider(ProviderSource.GameRuntime, TimeSpan.FromMilliseconds(60));

        ScanTimings timings = collector.Build();

        Assert.Equal(120, timings.HardwareMs);
        Assert.Equal(3, timings.Providers.Count);
        Assert.Equal(45, timings.FindProvider("wua")?.DurationMs);
        Assert.False(timings.FindProvider("catalog")?.Succeeded);
        Assert.Equal("TimeoutException: catálogo indisponível", timings.FindProvider("catalog")?.LastError);
        Assert.Equal(60, timings.FindProvider("winget")?.DurationMs);
        Assert.Null(timings.FindProvider("winget")?.LastError);
        Assert.True(timings.TotalMs >= 0);
    }

    [Fact]
    public void FormatInline_ListsHardwareWuaWingetCatalogAndTotal()
    {
        var collector = new ScanTimingsCollector();
        collector.RecordHardware(TimeSpan.FromMilliseconds(10));
        collector.RecordProvider(ProviderSource.WindowsUpdate, TimeSpan.FromMilliseconds(20));
        collector.RecordProvider(ProviderSource.GameRuntime, TimeSpan.FromMilliseconds(30));
        collector.RecordProvider(ProviderSource.MicrosoftUpdateCatalog, TimeSpan.FromMilliseconds(40));

        string line = collector.Build().FormatInline();

        Assert.Contains("hardware=10ms", line);
        Assert.Contains("wua=20ms", line);
        Assert.Contains("catalog=40ms", line);
        Assert.Contains("winget=30ms", line);
        Assert.Contains("total=", line);
    }

    [Fact]
    public void FormatInline_WithoutCatalog_ListsCatalogAsNotAvailable()
    {
        var collector = new ScanTimingsCollector();
        collector.RecordHardware(TimeSpan.FromMilliseconds(5));
        collector.RecordProvider(ProviderSource.WindowsUpdate, TimeSpan.FromMilliseconds(7));

        string line = collector.Build().FormatInline();

        Assert.Contains("catalog=n/a", line);
        Assert.Contains("winget=n/a", line);
    }

    [Fact]
    public void ToLogFields_ExposesExpectedKeys()
    {
        var collector = new ScanTimingsCollector();
        collector.RecordHardware(TimeSpan.FromMilliseconds(1));
        collector.RecordProvider(ProviderSource.WindowsUpdate, TimeSpan.FromMilliseconds(2));

        IReadOnlyDictionary<string, object?> fields = collector.Build().ToLogFields();

        Assert.Equal(1L, fields["hardwareMs"]);
        Assert.Equal(2L, fields["wuaMs"]);
        Assert.Equal(-1L, fields["catalogMs"]);
        Assert.Equal(-1L, fields["wingetMs"]);
        Assert.True(fields.ContainsKey("totalMs"));
    }
}
