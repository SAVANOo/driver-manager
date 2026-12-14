namespace DriverManager.Core.Installation;

/// <summary>
/// Progresso incremental em bytes reportado por um download individual.
/// </summary>
public sealed record DownloadBytesProgress(long BytesReceived, long? TotalBytes)
{
    public int Percentage => TotalBytes is > 0
        ? (int)Math.Clamp(BytesReceived * 100 / TotalBytes.Value, 0, 100)
        : 0;
}
