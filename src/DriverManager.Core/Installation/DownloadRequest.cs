namespace DriverManager.Core.Installation;

/// <summary>
/// Descrição de um pacote a ser baixado em lote.
/// </summary>
/// <param name="Url">The url value.</param>
/// <param name="DestinationPath">The destination path value.</param>
/// <param name="ExpectedSha256">The expected sha256 value.</param>
public sealed record DownloadRequest(
    string Url,
    string DestinationPath,
    string? ExpectedSha256 = null);
