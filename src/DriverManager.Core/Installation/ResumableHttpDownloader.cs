using System.Net;
using System.Net.Http.Headers;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;
using DriverManager.Core.Security;

namespace DriverManager.Core.Installation;

/// <summary>
/// Baixa pacotes de driver com staging em arquivo <c>.part</c>, retomada via HTTP Range
/// e aplicação de <see cref="DownloadPolicy"/> (HTTPS, allowlist de hosts, limites).
/// </summary>
public sealed class ResumableHttpDownloader : IResumableDownloader
{
    private const int BufferSize = 81920;

    private readonly HttpClient _httpClient;
    private readonly ISignatureValidator _signatureValidator;
    private readonly DownloadPolicy _policy;
    private readonly IAppLogger _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="ResumableHttpDownloader"/>.
    /// </summary>
    public ResumableHttpDownloader(
        HttpClient httpClient,
        ISignatureValidator signatureValidator,
        DownloadPolicy? policy = null,
        IAppLogger? logger = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _signatureValidator = signatureValidator ?? throw new ArgumentNullException(nameof(signatureValidator));
        _policy = policy ?? DownloadPolicy.Default;
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    /// <summary>
    /// Executes the download operation asynchronously.
    /// </summary>
    public async Task<string> DownloadAsync(
        string url,
        string destinationPath,
        string? expectedSha256 = null,
        IProgress<DownloadBytesProgress>? progress = null,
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

        var sourceUri = new Uri(url, UriKind.Absolute);
        ValidateUri(sourceUri, "URL de download");

        string partPath = destinationPath + ".part";
        long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;

        _logger.Log(
            LogLevel.Debug,
            "download.start",
            existingBytes > 0 ? "Retomando download de pacote." : "Iniciando download de pacote.",
            new Dictionary<string, object?>
            {
                ["host"] = sourceUri.Host,
                ["resumeFromBytes"] = existingBytes,
                ["hasExpectedChecksum"] = !string.IsNullOrWhiteSpace(expectedSha256)
            });

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(_policy.RequestTimeout);

        using HttpResponseMessage response = await SendFollowingRedirectsAsync(
            sourceUri,
            existingBytes,
            timeoutSource.Token);

        response.EnsureSuccessStatusCode();

        long? declaredLength = response.Content.Headers.ContentLength;
        if (declaredLength is not null && existingBytes + declaredLength > _policy.MaxBytes)
        {
            throw new OperationException(
                ErrorCode.DownloadSizeLimitExceeded,
                $"Download rejeitado: tamanho declarado ({existingBytes + declaredLength} bytes) excede o limite de {_policy.MaxBytes} bytes.");
        }

        string? contentType = response.Content.Headers.ContentType?.MediaType;
        if (!DownloadPolicy.IsAllowedContentType(contentType))
        {
            throw new OperationException(
                ErrorCode.DownloadUnexpectedContentType,
                $"Download rejeitado: Content-Type inesperado '{contentType}'.");
        }

        bool appendMode = existingBytes > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        FileMode fileMode = appendMode ? FileMode.Append : FileMode.Create;
        long written = appendMode ? existingBytes : 0;
        long? totalBytes = declaredLength is null
            ? null
            : appendMode ? existingBytes + declaredLength : declaredLength;
        bool exceededLimit = false;

        progress?.Report(new DownloadBytesProgress(written, totalBytes));

        await using (var fileStream = new FileStream(partPath, fileMode, FileAccess.Write, FileShare.None))
        await using (Stream networkStream = await response.Content.ReadAsStreamAsync(timeoutSource.Token))
        {
            byte[] buffer = new byte[BufferSize];
            int read;
            while ((read = await networkStream.ReadAsync(buffer, timeoutSource.Token)) > 0)
            {
                written += read;
                if (written > _policy.MaxBytes)
                {
                    exceededLimit = true;
                    break;
                }

                await fileStream.WriteAsync(buffer.AsMemory(0, read), timeoutSource.Token);
                progress?.Report(new DownloadBytesProgress(written, totalBytes));
            }
        }

        if (exceededLimit)
        {
            File.Delete(partPath);
            throw new OperationException(
                ErrorCode.DownloadSizeLimitExceeded,
                $"Download abortado: excedeu o limite de {_policy.MaxBytes} bytes.");
        }

        if (!string.IsNullOrWhiteSpace(expectedSha256))
        {
            bool validHash = await _signatureValidator.VerifyChecksumAsync(partPath, expectedSha256, cancellationToken);
            if (!validHash)
            {
                File.Delete(partPath);
                _logger.Log(LogLevel.Warning, "download.checksum", "Checksum SHA-256 invalido; arquivo descartado.");
                throw new OperationException(
                    ErrorCode.DownloadChecksumMismatch,
                    $"Checksum SHA-256 inválido para o arquivo baixado de '{url}'.");
            }
        }

        File.Move(partPath, destinationPath, overwrite: true);
        _logger.Log(LogLevel.Debug, "download.complete", "Download de pacote concluido.");
        return destinationPath;
    }

    private async Task<HttpResponseMessage> SendFollowingRedirectsAsync(
        Uri initialUri,
        long existingBytes,
        CancellationToken cancellationToken)
    {
        Uri currentUri = initialUri;
        int redirects = 0;

        while (true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            if (existingBytes > 0)
            {
                request.Headers.Range = new RangeHeaderValue(existingBytes, null);
            }

            HttpResponseMessage response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!IsRedirect(response.StatusCode))
            {
                return response;
            }

            Uri? location = response.Headers.Location;
            response.Dispose();

            if (location is null)
            {
                throw new OperationException(
                    ErrorCode.DownloadRedirectInvalid,
                    "Resposta de redirecionamento sem cabeçalho Location.");
            }

            redirects++;
            if (redirects > _policy.MaxRedirects)
            {
                throw new OperationException(
                    ErrorCode.DownloadRedirectLimit,
                    $"Download rejeitado: excedeu o limite de {_policy.MaxRedirects} redirecionamentos.");
            }

            currentUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
            ValidateUri(currentUri, "redirecionamento");
        }
    }

    private void ValidateUri(Uri uri, string context)
    {
        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new OperationException(
                ErrorCode.DownloadHttpsRequired,
                $"Download rejeitado: o {context} deve usar HTTPS ('{uri}').");
        }

        if (!_policy.IsHostAllowed(uri.Host))
        {
            throw new OperationException(
                ErrorCode.DownloadHostNotAllowed,
                $"Download rejeitado: host '{uri.Host}' não está na allowlist.");
        }
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
}
