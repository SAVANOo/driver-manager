using System.Net;
using System.Security.Cryptography;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Installation;

public sealed class ResumableHttpDownloaderTests : IDisposable
{
    private static readonly DownloadPolicy TestPolicy = new()
    {
        AllowedHosts = ["example.com", "cdn.example.com"],
        AllowedHostSuffixes = []
    };

    private readonly string _tempDir;

    public ResumableHttpDownloaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-dl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task DownloadAsync_ResumesFromExistingPartFile_AndValidatesSha256()
    {
        byte[] fullPayload = "0123456789ABCDEF-driver-payload"u8.ToArray();
        byte[] firstHalf = fullPayload[..10];
        byte[] secondHalf = fullPayload[10..];
        string expectedHash = Convert.ToHexString(SHA256.HashData(fullPayload));

        string destination = Path.Combine(_tempDir, "driver.cab");
        await File.WriteAllBytesAsync(destination + ".part", firstHalf);

        long? observedRangeStart = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            observedRangeStart = req.Headers.Range?.Ranges.FirstOrDefault()?.From;
            return new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(secondHalf)
            };
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);

        string resultPath = await downloader.DownloadAsync("https://example.com/driver.cab", destination, expectedHash);

        Assert.Equal(10, observedRangeStart);
        Assert.Equal(destination, resultPath);
        Assert.True(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
        Assert.Equal(fullPayload, await File.ReadAllBytesAsync(destination));
    }

    [Fact]
    public async Task DownloadAsync_WhenChecksumFails_ThrowsAndDeletesPartFile()
    {
        byte[] payload = "corrupted-data"u8.ToArray();
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);
        string destination = Path.Combine(_tempDir, "bad.cab");

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("https://example.com/bad.cab", destination, new string('f', 64)));

        Assert.Equal(ErrorCode.DownloadChecksumMismatch, error.ErrorCode);

        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    [Fact]
    public async Task DownloadAsync_RejectsNonHttpsScheme()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3])
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("http://example.com/driver.cab", Path.Combine(_tempDir, "x.cab")));

        Assert.Equal(ErrorCode.DownloadHttpsRequired, error.ErrorCode);
    }

    [Fact]
    public async Task DownloadAsync_RejectsHostOutsideAllowlist()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3])
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("https://untrusted.example.net/driver.cab", Path.Combine(_tempDir, "x.cab")));

        Assert.Equal(ErrorCode.DownloadHostNotAllowed, error.ErrorCode);
    }

    [Fact]
    public async Task DownloadAsync_RejectsCrossHostRedirect()
    {
        int calls = 0;
        var handler = new StubHttpMessageHandler(req =>
        {
            calls++;
            if (calls == 1)
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
                redirect.Headers.Location = new Uri("https://evil.example.org/payload.cab");
                return redirect;
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);
        string destination = Path.Combine(_tempDir, "redirect.cab");

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("https://example.com/driver.cab", destination));

        Assert.Equal(ErrorCode.DownloadHostNotAllowed, error.ErrorCode);

        Assert.False(File.Exists(destination));
    }

    [Fact]
    public async Task DownloadAsync_AcceptsSameHostRedirect()
    {
        int calls = 0;
        var handler = new StubHttpMessageHandler(req =>
        {
            calls++;
            if (calls == 1)
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
                redirect.Headers.Location = new Uri("https://cdn.example.com/payload.cab");
                return redirect;
            }

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([4, 5, 6]) };
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);
        string destination = Path.Combine(_tempDir, "redirect-ok.cab");

        await downloader.DownloadAsync("https://example.com/driver.cab", destination);

        Assert.Equal([4, 5, 6], await File.ReadAllBytesAsync(destination));
    }

    [Fact]
    public async Task DownloadAsync_RejectsPayloadAboveMaxBytes()
    {
        byte[] payload = new byte[64];
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(
            httpClient,
            new AuthenticodeSignatureValidator(),
            TestPolicy with { MaxBytes = 32 });
        string destination = Path.Combine(_tempDir, "big.cab");

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("https://example.com/big.cab", destination));

        Assert.Equal(ErrorCode.DownloadSizeLimitExceeded, error.ErrorCode);

        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    [Fact]
    public async Task DownloadAsync_RejectsUnexpectedContentType()
    {
        var handler = new StubHttpMessageHandler(_ =>
        {
            var content = new ByteArrayContent("<html>not a package</html>"u8.ToArray());
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            downloader.DownloadAsync("https://example.com/page", Path.Combine(_tempDir, "page.cab")));

        Assert.Equal(ErrorCode.DownloadUnexpectedContentType, error.ErrorCode);
    }

    [Theory]
    [InlineData("catalog.update.microsoft.com", true)]
    [InlineData("download.windowsupdate.com", true)]
    [InlineData("dl.delivery.mp.microsoft.com", true)]
    [InlineData("evil-microsoft.com", false)]
    [InlineData("microsoft.com.evil.io", false)]
    public void DownloadPolicy_ValidatesHostAllowlist(string host, bool expected)
    {
        Assert.Equal(expected, DownloadPolicy.Default.IsHostAllowed(host));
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
