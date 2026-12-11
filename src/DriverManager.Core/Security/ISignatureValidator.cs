using DriverManager.Core.Models;

namespace DriverManager.Core.Security;

/// <summary>
/// Validates file integrity (SHA-256) and Authenticode digital signatures.
/// </summary>
public interface ISignatureValidator
{
    SignatureStatus VerifyAuthenticode(string filePath);

    Task<bool> VerifyChecksumAsync(
        string filePath,
        string expectedSha256,
        CancellationToken cancellationToken = default);
}
