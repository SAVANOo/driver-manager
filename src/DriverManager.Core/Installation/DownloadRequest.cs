namespace DriverManager.Core.Installation;

/// <summary>
/// Descrição de um pacote a ser baixado em lote.
/// </summary>
public sealed record DownloadRequest(
    string Url,
    string DestinationPath,
    string? ExpectedSha256 = null);
