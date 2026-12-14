namespace DriverManager.Core.Installation;

/// <summary>
/// Executa downloads em paralelo limitando a concorrência com <see cref="SemaphoreSlim"/>
/// e reportando progresso por item (índice, total e bytes recebidos).
/// </summary>
public sealed class ParallelDownloadCoordinator
{
    /// <summary>
    /// Holds the default max concurrency value.
    /// </summary>
    public const int DefaultMaxConcurrency = 2;

    private readonly IResumableDownloader _downloader;
    private readonly int _maxConcurrency;

    /// <summary>
    /// Initializes a new instance of <see cref="ParallelDownloadCoordinator"/>.
    /// </summary>
    public ParallelDownloadCoordinator(IResumableDownloader downloader, int maxConcurrency = DefaultMaxConcurrency)
    {
        _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
        if (maxConcurrency < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxConcurrency),
                maxConcurrency,
                "O limite de downloads paralelos deve ser maior que zero.");
        }

        _maxConcurrency = maxConcurrency;
    }

    /// <summary>
    /// Gets or sets the max concurrency.
    /// </summary>
    public int MaxConcurrency => _maxConcurrency;

    /// <summary>
    /// Executes the download all operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<DownloadResult>> DownloadAllAsync(
        IReadOnlyList<DownloadRequest> requests,
        IProgress<DownloadItemProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (requests.Count == 0)
        {
            return [];
        }

        using var gate = new SemaphoreSlim(_maxConcurrency, _maxConcurrency);
        var results = new DownloadResult[requests.Count];
        var tasks = new Task[requests.Count];

        for (int index = 0; index < requests.Count; index++)
        {
            int capturedIndex = index;
            tasks[index] = DownloadOneAsync(
                capturedIndex,
                requests.Count,
                requests[capturedIndex],
                gate,
                results,
                progress,
                cancellationToken);
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return results;
    }

    private async Task DownloadOneAsync(
        int index,
        int totalItems,
        DownloadRequest request,
        SemaphoreSlim gate,
        DownloadResult[] results,
        IProgress<DownloadItemProgress>? progress,
        CancellationToken cancellationToken)
    {
        int itemIndex = index + 1;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            progress?.Report(new DownloadItemProgress(itemIndex, totalItems, request.DestinationPath, 0, null));

            IProgress<DownloadBytesProgress>? itemProgress = progress is null
                ? null
                : new ItemBytesProgress(progress, itemIndex, totalItems, request.DestinationPath);

            try
            {
                string filePath = await _downloader.DownloadAsync(
                    request.Url,
                    request.DestinationPath,
                    request.ExpectedSha256,
                    itemProgress,
                    cancellationToken).ConfigureAwait(false);

                long bytes = File.Exists(filePath) ? new FileInfo(filePath).Length : 0;
                progress?.Report(new DownloadItemProgress(
                    itemIndex,
                    totalItems,
                    request.DestinationPath,
                    bytes,
                    bytes,
                    IsCompleted: true));

                results[index] = new DownloadResult(request, Succeeded: true, filePath, ErrorMessage: null);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                results[index] = new DownloadResult(request, Succeeded: false, FilePath: null, ex.Message);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private sealed class ItemBytesProgress(
        IProgress<DownloadItemProgress> inner,
        int itemIndex,
        int totalItems,
        string destinationPath) : IProgress<DownloadBytesProgress>
    {
        public void Report(DownloadBytesProgress value) =>
            inner.Report(new DownloadItemProgress(
                itemIndex,
                totalItems,
                destinationPath,
                value.BytesReceived,
                value.TotalBytes));
    }
}
