using DriverManager.Core.Models;

namespace DriverManager.Core.Security;

/// <summary>
/// Validates file integrity (SHA-256) and Authenticode digital signatures.
/// </summary>
public interface ISignatureValidator
{
    /// <summary>
    /// Executes the verify authenticode operation.
    /// </summary>
    SignatureStatus VerifyAuthenticode(string filePath);

    /// <summary>
    /// Executes the verify checksum operation asynchronously.
    /// </summary>
    Task<bool> VerifyChecksumAsync(
        string filePath,
        string expectedSha256,
        CancellationToken cancellationToken = default);
}
