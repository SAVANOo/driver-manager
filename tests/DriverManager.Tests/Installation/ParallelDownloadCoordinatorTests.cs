using System.Collections.Concurrent;
using System.Net;
using DriverManager.Core.Installation;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Installation;

public sealed class ParallelDownloadCoordinatorTests : IDisposable
{
    private static readonly DownloadPolicy TestPolicy = new()
    {
        AllowedHosts = ["example.com"],
        AllowedHostSuffixes = []
    };

    private readonly string _tempDir;

    public ParallelDownloadCoordinatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-pdl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task DownloadAllAsync_TwoPackages_DoesNotExceedConfiguredLimit()
    {
        var downloader = new TrackingDownloader(delayMs: 40);
        var coordinator = new ParallelDownloadCoordinator(downloader, maxConcurrency: 1);

        IReadOnlyList<DownloadResult> results = await coordinator.DownloadAllAsync(
        [
            new DownloadRequest("https://example.com/a.cab", Path.Combine(_tempDir, "a.cab")),
            new DownloadRequest("https://example.com/b.cab", Path.Combine(_tempDir, "b.cab"))
        ]);

        Assert.Equal(1, coordinator.MaxConcurrency);
        Assert.Equal(1, downloader.MaxActive);
        Assert.All(results, static r => Assert.True(r.Succeeded));
    }

    [Fact]
    public async Task DownloadAllAsync_MoreItemsThanLimit_KeepsConcurrencyBounded()
    {
        var downloader = new TrackingDownloader(delayMs: 40);
        var coordinator = new ParallelDownloadCoordinator(downloader, maxConcurrency: 2);

        var requests = Enumerable.Range(1, 5)
            .Select(i => new DownloadRequest($"https://example.com/{i}.cab", Path.Combine(_tempDir, $"p{i}.cab")))
            .ToList();

        IReadOnlyList<DownloadResult> results = await coordinator.DownloadAllAsync(requests);

        Assert.Equal(5, results.Count);
        Assert.All(results, static r => Assert.True(r.Succeeded));
        Assert.InRange(downloader.MaxActive, 1, 2);
        Assert.Equal(2, downloader.MaxActive);
    }

    [Fact]
    public async Task DownloadAllAsync_ReportsPerItemProgressAndCompletion()
    {
        var downloader = new TrackingDownloader(delayMs: 5);
        var coordinator = new ParallelDownloadCoordinator(downloader, maxConcurrency: 2);
        var reported = new ConcurrentQueue<DownloadItemProgress>();
        var progress = new InlineProgress<DownloadItemProgress>(reported.Enqueue);

        IReadOnlyList<DownloadResult> results = await coordinator.DownloadAllAsync(
        [
            new DownloadRequest("https://example.com/a.cab", Path.Combine(_tempDir, "a.cab")),
            new DownloadRequest("https://example.com/b.cab", Path.Combine(_tempDir, "b.cab"))
        ],
        progress);

        Assert.All(results, static r => Assert.True(r.Succeeded));
        DownloadItemProgress[] snapshot = reported.ToArray();

        Assert.All(snapshot, static p => Assert.Equal(2, p.TotalItems));
        Assert.Contains(snapshot, static p => p.ItemIndex == 1);
        Assert.Contains(snapshot, static p => p.ItemIndex == 2);

        foreach (int itemIndex in new[] { 1, 2 })
        {
            DownloadItemProgress[] itemUpdates = snapshot.Where(p => p.ItemIndex == itemIndex).ToArray();
            Assert.Contains(itemUpdates, static p => p.BytesReceived == 2 && p.Percentage == 50);
            Assert.Contains(itemUpdates, static p => p.IsCompleted && p.Percentage == 100);
        }
    }

    [Fact]
    public async Task DownloadAllAsync_ResumesPartialFileAndReportsResumedProgress()
    {
        byte[] fullPayload = "0123456789ABCDEF-driver-payload"u8.ToArray();
        byte[] firstHalf = fullPayload[..10];
        byte[] secondHalf = fullPayload[10..];

        string destination = Path.Combine(_tempDir, "resumed.cab");
        await File.WriteAllBytesAsync(destination + ".part", firstHalf);

        long? observedRangeStart = null;
        var handler = new StubHttpMessageHandler(request =>
        {
            observedRangeStart = request.Headers.Range?.Ranges.FirstOrDefault()?.From;
            return new HttpResponseMessage(HttpStatusCode.PartialContent)
            {
                Content = new ByteArrayContent(secondHalf)
            };
        });

        using var httpClient = new HttpClient(handler);
        var downloader = new ResumableHttpDownloader(httpClient, new AuthenticodeSignatureValidator(), TestPolicy);
        var coordinator = new ParallelDownloadCoordinator(downloader, maxConcurrency: 2);
        var reported = new ConcurrentQueue<DownloadItemProgress>();

        IReadOnlyList<DownloadResult> results = await coordinator.DownloadAllAsync(
            [new DownloadRequest("https://example.com/resumed.cab", destination)],
            new InlineProgress<DownloadItemProgress>(reported.Enqueue));

        DownloadResult result = Assert.Single(results);
        Assert.True(result.Succeeded);
        Assert.Equal(10, observedRangeStart);
        Assert.Equal(fullPayload, await File.ReadAllBytesAsync(destination));
        Assert.False(File.Exists(destination + ".part"));
        Assert.Contains(reported, static p => p.BytesReceived == 10);
        Assert.Contains(reported, static p => p.IsCompleted && p.Percentage == 100);
    }

    [Fact]
    public async Task DownloadAllAsync_WhenSingleItemFails_KeepsOtherResults()
    {
        var downloader = new FailingOnceDownloader();
        var coordinator = new ParallelDownloadCoordinator(downloader, maxConcurrency: 2);

        IReadOnlyList<DownloadResult> results = await coordinator.DownloadAllAsync(
        [
            new DownloadRequest("https://example.com/fail.cab", Path.Combine(_tempDir, "fail.cab")),
            new DownloadRequest("https://example.com/ok.cab", Path.Combine(_tempDir, "ok.cab"))
        ]);

        Assert.False(results[0].Succeeded);
        Assert.NotNull(results[0].ErrorMessage);
        Assert.True(results[1].Succeeded);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    private sealed class TrackingDownloader(int delayMs) : IResumableDownloader
    {
        private int _active;
        private int _maxActive;

        public int MaxActive => Volatile.Read(ref _maxActive);

        public async Task<string> DownloadAsync(
            string url,
            string destinationPath,
            string? expectedSha256 = null,
            IProgress<DownloadBytesProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            int current = Interlocked.Increment(ref _active);
            UpdateMax(current);
            try
            {
                await Task.Delay(delayMs, cancellationToken);
                progress?.Report(new DownloadBytesProgress(2, 4));
                Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                await File.WriteAllTextAsync(destinationPath, "data", cancellationToken);
                progress?.Report(new DownloadBytesProgress(4, 4));
                return destinationPath;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }

        private void UpdateMax(int current)
        {
            int observed;
            while (current > (observed = Volatile.Read(ref _maxActive)))
            {
                if (Interlocked.CompareExchange(ref _maxActive, current, observed) == observed)
                {
                    return;
                }
            }
        }
    }

    private sealed class FailingOnceDownloader : IResumableDownloader
    {
        public async Task<string> DownloadAsync(
            string url,
            string destinationPath,
            string? expectedSha256 = null,
            IProgress<DownloadBytesProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (url.Contains("fail", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("falha simulada");
            }

            await File.WriteAllTextAsync(destinationPath, "ok", cancellationToken);
            return destinationPath;
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
