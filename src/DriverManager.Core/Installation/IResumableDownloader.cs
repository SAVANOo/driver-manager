namespace DriverManager.Core.Installation;

/// <summary>
/// Downloads files with HTTP Range resume support and optional SHA-256 verification.
/// </summary>
public interface IResumableDownloader
{
    /// <summary>
    /// Executes the download operation asynchronously.
    /// </summary>
    Task<string> DownloadAsync(
        string url,
        string destinationPath,
        string? expectedSha256 = null,
        IProgress<DownloadBytesProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
