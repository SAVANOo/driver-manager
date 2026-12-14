namespace DriverManager.Core.Models;

/// <summary>
/// Represents an available driver package or game runtime from a catalog provider.
/// </summary>
/// <param name="PackageId">The package id value.</param>
/// <param name="Source">The source value.</param>
/// <param name="Title">The title value.</param>
/// <param name="Manufacturer">The manufacturer value.</param>
/// <param name="MatchingHardwareIds">The matching hardware ids value.</param>
/// <param name="Version">The version value.</param>
/// <param name="ReleaseDate">The release date value.</param>
/// <param name="DownloadUrl">The download url value.</param>
/// <param name="ChecksumSha256">The checksum sha256 value.</param>
/// <param name="SignatureStatus">The signature status value.</param>
/// <param name="IsWhql">The is whql value.</param>
/// <param name="InstallCommand">The install command value.</param>
/// <param name="IsOptional">The is optional value.</param>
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
