namespace DriverManager.Core.Installation;

/// <summary>
/// Limites de segurança aplicados à extração de pacotes de driver, protegendo
/// contra zip bombs e path traversal.
/// </summary>
public sealed record ExtractionPolicy
{
    public static ExtractionPolicy Default { get; } = new();

    public long MaxTotalUncompressedBytes { get; init; } = 4L * 1024 * 1024 * 1024;

    public int MaxEntries { get; init; } = 5000;

    public double MaxCompressionRatio { get; init; } = 200d;

    public int MaxInfFiles { get; init; } = 50;
}
