using DriverManager.Core.System;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Testa conectividade HTTPS com o Microsoft Update Catalog sem persistir cache.
/// </summary>
public sealed class HttpNetworkDoctorProbe : IDoctorNetworkProbe
{
    private static readonly Uri ProbeUri = new("https://catalog.update.microsoft.com/");
    private readonly HttpMessageHandler? _handler;
    private readonly TimeSpan _timeout;

    /// <summary>
    /// Initializes a new instance of <see cref="HttpNetworkDoctorProbe"/>.
    /// </summary>
    public HttpNetworkDoctorProbe(HttpMessageHandler? handler = null, TimeSpan? timeout = null)
    {
        _handler = handler;
        _timeout = timeout ?? TimeSpan.FromSeconds(5);
    }

    /// <summary>
    /// Executes the check operation asynchronously.
    /// </summary>
    public async Task<DoctorCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient(_handler ?? new HttpClientHandler { AllowAutoRedirect = false }, disposeHandler: _handler is null)
        {
            Timeout = _timeout
        };

        try
        {
            using HttpResponseMessage response = await client.GetAsync(
                ProbeUri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            int code = (int)response.StatusCode;
            return new DoctorCheckResult(
                DoctorStatus.Ok,
                $"Rede alcançável ({ProbeUri.Host}, HTTP {code}).",
                new Dictionary<string, string> { ["endpoint"] = ProbeUri.ToString() });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return new DoctorCheckResult(
                DoctorStatus.Warning,
                $"Sem conectividade com {ProbeUri.Host} ({ex.GetType().Name}).",
                new Dictionary<string, string> { ["endpoint"] = ProbeUri.ToString() });
        }
    }
}
