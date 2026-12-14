using DriverManager.Core.System;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Verifica as fontes de fallback da interface Windows (Segoe UI e Consolas)
/// no diretório de fontes do sistema, sem instalar ou alterar nada.
/// </summary>
public sealed class SystemFontDoctorProbe : IDoctorFontProbe
{
    private static readonly (string Label, string FileName)[] RequiredFonts =
    [
        ("Segoe UI", "segoeui.ttf"),
        ("Consolas", "consola.ttf")
    ];

    private readonly string _fontsDirectory;

    /// <summary>
    /// Initializes a new instance of <see cref="SystemFontDoctorProbe"/>.
    /// </summary>
    public SystemFontDoctorProbe(string? fontsDirectory = null)
    {
        _fontsDirectory = string.IsNullOrWhiteSpace(fontsDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.Fonts)
            : fontsDirectory;
    }

    /// <summary>
    /// Executes the check operation.
    /// </summary>
    public DoctorCheckResult Check()
    {
        var missing = new List<string>();
        foreach ((string label, string fileName) in RequiredFonts)
        {
            if (!File.Exists(Path.Combine(_fontsDirectory, fileName)))
            {
                missing.Add(label);
            }
        }

        var details = new Dictionary<string, string>
        {
            ["available"] = string.Join(", ", RequiredFonts.Select(static f => f.Label).Where(label => !missing.Contains(label))),
            ["missing"] = string.Join(", ", missing)
        };

        if (missing.Count == 0)
        {
            return new DoctorCheckResult(DoctorStatus.Ok, "Fontes de interface e fallback disponíveis.", details);
        }

        return new DoctorCheckResult(
            DoctorStatus.Warning,
            $"Fontes ausentes: {string.Join(", ", missing)}.",
            details);
    }
}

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
