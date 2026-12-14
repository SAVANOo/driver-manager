namespace DriverManager.Core.Installation;

/// <summary>
/// Progresso de um item dentro de um lote de downloads paralelos.
/// </summary>
/// <param name="ItemIndex">The item index value.</param>
/// <param name="TotalItems">The total items value.</param>
/// <param name="DestinationPath">The destination path value.</param>
/// <param name="BytesReceived">The bytes received value.</param>
/// <param name="TotalBytes">The total bytes value.</param>
/// <param name="IsCompleted">The is completed value.</param>
public sealed record DownloadItemProgress(
    int ItemIndex,
    int TotalItems,
    string DestinationPath,
    long BytesReceived,
    long? TotalBytes,
    bool IsCompleted = false)
{
    /// <summary>
    /// Gets or sets the percentage.
    /// </summary>
    public int Percentage => TotalBytes is > 0
        ? (int)Math.Clamp(BytesReceived * 100 / TotalBytes.Value, 0, 100)
        : IsCompleted ? 100 : 0;
}
