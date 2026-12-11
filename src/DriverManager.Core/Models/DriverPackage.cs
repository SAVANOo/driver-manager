namespace DriverManager.Core.Models;

/// <summary>
/// Represents an available driver package or game runtime from a catalog provider.
/// </summary>
public sealed record DriverPackage(
    string PackageId,
    ProviderSource Source,
    string Title,
    string? Manufacturer,
    IReadOnlyList<string> MatchingHardwareIds,
    string? Version,
    DateOnly? ReleaseDate,
    string? DownloadUrl,
    string? ChecksumSha256,
    SignatureStatus SignatureStatus,
    bool IsWhql,
    string? InstallCommand = null,
    bool IsOptional = false);
