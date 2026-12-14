namespace DriverManager.Core.Diagnostics;

/// <summary>Resultado da verificação do próprio executável (SHA-256 e Authenticode).</summary>
/// <param name="Path">The path value.</param>
/// <param name="Sha256">The sha256 value.</param>
/// <param name="AuthenticodeStatus">The authenticode status value.</param>
/// <param name="Status">The status value.</param>
/// <param name="Summary">The summary value.</param>
public sealed record DoctorBinaryResult(
    string Path,
    string Sha256,
    string AuthenticodeStatus,
    DoctorStatus Status,
    string Summary);
