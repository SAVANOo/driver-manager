using System.Security.Cryptography;
using DriverManager.Core.Models;
using DriverManager.Core.Security;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Calcula o SHA-256 e verifica a assinatura Authenticode do executável atual
/// (somente leitura, sem escrever arquivos).
/// </summary>
public sealed class SelfBinaryDoctorProbe : IDoctorBinaryProbe
{
    private readonly string? _executablePath;
    private readonly ISignatureValidator _signatureValidator;

    /// <summary>
    /// Initializes a new instance of <see cref="SelfBinaryDoctorProbe"/>.
    /// </summary>
    public SelfBinaryDoctorProbe(
        string? executablePath = null,
        ISignatureValidator? signatureValidator = null)
    {
        _executablePath = executablePath;
        _signatureValidator = signatureValidator ?? new AuthenticodeSignatureValidator();
    }

    /// <summary>
    /// Executes the inspect operation asynchronously.
    /// </summary>
    public async Task<DoctorBinaryResult> InspectAsync(CancellationToken cancellationToken = default)
    {
        string? path = string.IsNullOrWhiteSpace(_executablePath)
            ? Environment.ProcessPath
            : _executablePath;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new DoctorBinaryResult(
                Path: path ?? string.Empty,
                Sha256: string.Empty,
                AuthenticodeStatus: SignatureStatus.Unknown.ToString(),
                Status: DoctorStatus.Error,
                Summary: "Executável atual não localizado para verificação.");
        }

        await using FileStream stream = File.OpenRead(path);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
        string sha256 = Convert.ToHexString(hash).ToLowerInvariant();

        SignatureStatus signature = _signatureValidator.VerifyAuthenticode(path);
        DoctorStatus status = signature switch
        {
            SignatureStatus.Valid => DoctorStatus.Ok,
            SignatureStatus.Invalid => DoctorStatus.Error,
            _ => DoctorStatus.Warning
        };

        string summary = signature switch
        {
            SignatureStatus.Valid => "Executável com assinatura Authenticode válida.",
            SignatureStatus.Invalid => "Assinatura Authenticode inválida no executável.",
            SignatureStatus.Unsigned => "Executável sem assinatura Authenticode (build de desenvolvimento).",
            _ => "Não foi possível determinar a assinatura Authenticode do executável."
        };

        return new DoctorBinaryResult(
            Path: path,
            Sha256: sha256,
            AuthenticodeStatus: signature.ToString(),
            Status: status,
            Summary: summary);
    }
}
