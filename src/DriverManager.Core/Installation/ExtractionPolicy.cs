namespace DriverManager.Core.Installation;

/// <summary>
/// Limites de segurança aplicados à extração de pacotes de driver, protegendo
/// contra zip bombs e path traversal.
/// </summary>
public sealed record ExtractionPolicy
{
    /// <summary>
    /// Gets or sets the default.
    /// </summary>
    public static ExtractionPolicy Default { get; } = new();

    /// <summary>
    /// Gets or sets the max total uncompressed bytes.
    /// </summary>
    public long MaxTotalUncompressedBytes { get; init; } = 4L * 1024 * 1024 * 1024;

    /// <summary>
    /// Gets or sets the max entries.
    /// </summary>
    public int MaxEntries { get; init; } = 5000;

    /// <summary>
    /// Gets or sets the max compression ratio.
    /// </summary>
    public double MaxCompressionRatio { get; init; } = 200d;

    /// <summary>
    /// Gets or sets the max inf files.
    /// </summary>
    public int MaxInfFiles { get; init; } = 50;
}
