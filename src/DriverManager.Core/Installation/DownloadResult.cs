namespace DriverManager.Core.Installation;

/// <summary>
/// Resultado individual de um download executado em lote.
/// </summary>
public sealed record DownloadResult(
    DownloadRequest Request,
    bool Succeeded,
    string? FilePath,
    string? ErrorMessage);
