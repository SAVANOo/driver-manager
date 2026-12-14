namespace DriverManager.Core.Installation;

/// <summary>
/// Resultado individual de um download executado em lote.
/// </summary>
/// <param name="Request">The request value.</param>
/// <param name="Succeeded">The succeeded value.</param>
/// <param name="FilePath">The file path value.</param>
/// <param name="ErrorMessage">The error message value.</param>
public sealed record DownloadResult(
    DownloadRequest Request,
    bool Succeeded,
    string? FilePath,
    string? ErrorMessage);
