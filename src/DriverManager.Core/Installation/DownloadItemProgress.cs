namespace DriverManager.Core.Installation;

/// <summary>
/// Progresso de um item dentro de um lote de downloads paralelos.
/// </summary>
public sealed record DownloadItemProgress(
    int ItemIndex,
    int TotalItems,
    string DestinationPath,
    long BytesReceived,
    long? TotalBytes,
    bool IsCompleted = false)
{
    public int Percentage => TotalBytes is > 0
        ? (int)Math.Clamp(BytesReceived * 100 / TotalBytes.Value, 0, 100)
        : IsCompleted ? 100 : 0;
}
