using System.Net;
using DriverManager.Core.Catalog;
using DriverManager.Core.Models;
using DriverManager.Core.Persistence;

namespace DriverManager.Tests.Catalog;

public sealed class MicrosoftUpdateCatalogProviderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteStateRepository _repository;

    public MicrosoftUpdateCatalogProviderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-muc-{Guid.NewGuid():N}");
        _repository = new SqliteStateRepository(Path.Combine(_tempDir, "state.db"));
    }

    [Fact]
    public async Task SearchAsync_ParsesResponse_ResolvesCabUrl_AndCachesResult()
    {
        int requestCount = 0;
        var handler = new StubHttpMessageHandler(req =>
        {
            requestCount++;
            if (req.RequestUri!.AbsolutePath.Contains("Search.aspx", StringComparison.OrdinalIgnoreCase))
            {
                const string html = """
                    <table>
                      <tr id="aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee_R0">
                        <td></td>
                        <td><a>Intel Graphics Driver</a></td>
                        <td>Windows 11</td>
                        <td>Drivers</td>
                        <td>10/15/2026</td>
                        <td>32.0.101.8000</td>
                      </tr>
                    </table>
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) };
            }

            const string dialog = "url = 'https://catalog.s.download.windowsupdate.com/driver.cab'";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(dialog) };
        });

        using var http = new HttpClient(handler);
        var provider = new MicrosoftUpdateCatalogProvider(http, _repository, maxHardwareQueries: 2);

        IReadOnlyList<DeviceInventoryItem> inventory =
        [
            new DeviceInventoryItem(
                new Device("DEV1", "Intel Graphics", "Intel", "Display", [@"PCI\VEN_8086&DEV_A7AB"], [], DeviceStatus.Ok, 0),
                null)
        ];

        IReadOnlyList<DriverPackage> first = await provider.SearchAsync(inventory);
        DriverPackage pkg = Assert.Single(first);
        Assert.Equal("muc:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", pkg.PackageId);
        Assert.Equal("32.0.101.8000", pkg.Version);
        Assert.Equal("https://catalog.s.download.windowsupdate.com/driver.cab", pkg.DownloadUrl);
        Assert.Equal(2, requestCount);

        // Second call should hit SQLite cache and make 0 additional HTTP requests.
        IReadOnlyList<DriverPackage> second = await provider.SearchAsync(inventory);
        Assert.Single(second);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task SearchAsync_WhenHttpFails_ReturnsEmptyGracefully()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var http = new HttpClient(handler);
        var provider = new MicrosoftUpdateCatalogProvider(http, _repository);

        IReadOnlyList<DeviceInventoryItem> inventory =
        [
            new DeviceInventoryItem(
                new Device("DEV1", "GPU", "NVIDIA", "Display", [@"PCI\VEN_10DE&DEV_28E1"], [], DeviceStatus.Ok, 0),
                null)
        ];

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(inventory);
        Assert.Empty(packages);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
