using System.Diagnostics;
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
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            requestCount++;
            Assert.Equal("catalog.update.microsoft.com", req.RequestUri!.Host);
            if (req.RequestUri.AbsolutePath.Contains("Search.aspx", StringComparison.OrdinalIgnoreCase))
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
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
            }

            const string dialog = "url = 'https://catalog.s.download.windowsupdate.com/driver.cab'";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(dialog) });
        });

        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, maxHardwareQueries: 2);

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
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());
        Assert.Empty(packages);
    }

    [Fact]
    public async Task SearchAsync_WhenRequestTimesOut_ReturnsEmptyGracefully()
    {
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        CatalogScrapingPolicy policy = CatalogScrapingPolicy.Default with
        {
            RequestTimeout = TimeSpan.FromMilliseconds(50)
        };
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, policy);

        Stopwatch stopwatch = Stopwatch.StartNew();
        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());
        stopwatch.Stop();

        Assert.Empty(packages);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Timeout não foi aplicado: {stopwatch.Elapsed}");
    }

    [Fact]
    public async Task SearchAsync_WhenContentLengthExceedsLimit_ReturnsEmpty()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('a', 1024)) }));
        CatalogScrapingPolicy policy = CatalogScrapingPolicy.Default with { MaxResponseBytes = 128 };
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, policy);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());

        Assert.Empty(packages);
    }

    [Fact]
    public async Task SearchAsync_WhenStreamedBodyExceedsLimit_ReturnsEmpty()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamingContent(new byte[1024]) }));
        CatalogScrapingPolicy policy = CatalogScrapingPolicy.Default with { MaxResponseBytes = 128 };
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, policy);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());

        Assert.Empty(packages);
    }

    [Fact]
    public async Task SearchAsync_WhenBaseUriHostIsNotAllowed_DoesNotSendRequest()
    {
        int requestCount = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        CatalogScrapingPolicy policy = CatalogScrapingPolicy.Default with
        {
            BaseUri = new Uri("https://evil.example/")
        };
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, policy);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());

        Assert.Empty(packages);
        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task SearchAsync_StopsAtConfiguredPaginationLimit()
    {
        int searchRequests = 0;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("Search.aspx", StringComparison.OrdinalIgnoreCase))
            {
                searchRequests++;
                int page = req.RequestUri.Query.Contains("page=2", StringComparison.Ordinal) ? 2 : 1;
                string rows = BuildSearchRows(page, count: 10);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(rows) });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(string.Empty) });
        });
        CatalogScrapingPolicy policy = CatalogScrapingPolicy.Default with
        {
            MaxSearchPages = 2,
            SearchPageSize = 10,
            MaxResultsPerQuery = 100
        };
        var provider = new MicrosoftUpdateCatalogProvider(_repository, handler, policy);

        IReadOnlyList<DriverPackage> packages = await provider.SearchAsync(CreateInventory());

        Assert.Equal(2, searchRequests);
        Assert.Equal(20, packages.Count);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static DeviceInventoryItem[] CreateInventory() =>
    [
        new DeviceInventoryItem(
            new Device("DEV1", "GPU", "NVIDIA", "Display", [@"PCI\VEN_10DE&DEV_28E1"], [], DeviceStatus.Ok, 0),
            null)
    ];

    private static string BuildSearchRows(int page, int count)
    {
        var builder = new System.Text.StringBuilder("<table>");
        for (int i = 0; i < count; i++)
        {
            string id = $"00000000-0000-0000-0000-{page:D4}{i:D8}";
            builder.Append(System.Globalization.CultureInfo.InvariantCulture,
                $"<tr id=\"{id}_R{i}\"><td></td><td>Driver {page}-{i}</td><td>Windows 11</td><td>Drivers</td><td>10/15/2026</td><td>1.0.0.{i}</td></tr>");
        }

        builder.Append("</table>");
        return builder.ToString();
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }

    private sealed class StreamingContent(byte[] payload) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            stream.WriteAsync(payload, 0, payload.Length);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
