using System.Net;
using System.Security.Cryptography;
using DriverManager.Core.Installation;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Installation;

public sealed class ResumableHttpDownloaderTests : IDisposable
{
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
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator());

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
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator());
        string destination = Path.Combine(_tempDir, "bad.cab");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            downloader.DownloadAsync("https://example.com/bad.cab", destination, new string('f', 64)));

        Assert.False(File.Exists(destination));
        Assert.False(File.Exists(destination + ".part"));
    }

    public void Dispose()
    {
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
