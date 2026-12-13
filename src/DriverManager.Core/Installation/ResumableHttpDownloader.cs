using System.Net;
using System.Net.Http.Headers;
using DriverManager.Core.Observability;
using DriverManager.Core.Security;

namespace DriverManager.Core.Installation;

/// <summary>
/// Downloads driver packages using .part staging files and HTTP Range resume.
/// </summary>
public sealed class ResumableHttpDownloader : IResumableDownloader
{
    private readonly HttpClient _httpClient;
    private readonly ISignatureValidator _signatureValidator;
    private readonly IAppLogger _logger;

    public ResumableHttpDownloader(HttpClient httpClient, ISignatureValidator signatureValidator, IAppLogger? logger = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _signatureValidator = signatureValidator ?? throw new ArgumentNullException(nameof(signatureValidator));
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    public async Task<string> DownloadAsync(
        string url,
        string destinationPath,
        string? expectedSha256 = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("Download URL cannot be empty.", nameof(url));
        }

        string? parentDir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        string partPath = destinationPath + ".part";
        long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;

        _logger.Log(
            LogLevel.Debug,
            "download.start",
            existingBytes > 0 ? "Retomando download de pacote." : "Iniciando download de pacote.",
            new Dictionary<string, object?>
            {
                ["host"] = Uri.TryCreate(url, UriKind.Absolute, out Uri? parsedUri) ? parsedUri.Host : "invalid",
                ["resumeFromBytes"] = existingBytes,
                ["hasExpectedChecksum"] = !string.IsNullOrWhiteSpace(expectedSha256)
            });

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (existingBytes > 0)
        {
            request.Headers.Range = new RangeHeaderValue(existingBytes, null);
        }

        using HttpResponseMessage response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        bool appendMode = existingBytes > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        FileMode fileMode = appendMode ? FileMode.Append : FileMode.Create;

        await using (var fileStream = new FileStream(partPath, fileMode, FileAccess.Write, FileShare.None))
        await using (Stream networkStream = await response.Content.ReadAsStreamAsync(cancellationToken))
        {
            await networkStream.CopyToAsync(fileStream, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(expectedSha256))
        {
            bool validHash = await _signatureValidator.VerifyChecksumAsync(partPath, expectedSha256, cancellationToken);
            if (!validHash)
            {
                File.Delete(partPath);
                _logger.Log(LogLevel.Warning, "download.checksum", "Checksum SHA-256 invalido; arquivo descartado.");
                throw new InvalidOperationException($"Checksum SHA-256 inválido para o arquivo baixado de '{url}'.");
            }
        }

        File.Move(partPath, destinationPath, overwrite: true);
        _logger.Log(LogLevel.Debug, "download.complete", "Download de pacote concluido.");
        return destinationPath;
    }
}
