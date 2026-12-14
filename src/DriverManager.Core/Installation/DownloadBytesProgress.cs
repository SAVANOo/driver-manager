namespace DriverManager.Core.Installation;

/// <summary>
/// Progresso incremental em bytes reportado por um download individual.
/// </summary>
/// <param name="BytesReceived">The bytes received value.</param>
/// <param name="TotalBytes">The total bytes value.</param>
public sealed record DownloadBytesProgress(long BytesReceived, long? TotalBytes)
{
    /// <summary>
    /// Gets or sets the percentage.
    /// </summary>
    public int Percentage => TotalBytes is > 0
        ? (int)Math.Clamp(BytesReceived * 100 / TotalBytes.Value, 0, 100)
        : 0;
}
