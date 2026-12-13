using System.Security.Cryptography;
using DriverManager.Core.Models;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Security;

public sealed class AuthenticodeSignatureValidatorTests : IDisposable
{
    private readonly string _tempDir;

    public AuthenticodeSignatureValidatorTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-sig-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void VerifyAuthenticode_SignedWindowsBinary_ReturnsValid()
    {
        string dotnetPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "dotnet",
            "dotnet.exe");
        var validator = new AuthenticodeSignatureValidator();

        SignatureStatus status = validator.VerifyAuthenticode(dotnetPath);

        Assert.Equal(SignatureStatus.Valid, status);
    }

    [Fact]
    public void VerifyAuthenticode_UnsignedTempFile_ReturnsUnsigned()
    {
        string tempFile = Path.Combine(_tempDir, "unsigned.bin");
        File.WriteAllText(tempFile, "plain unsigned payload");

        var validator = new AuthenticodeSignatureValidator();
        SignatureStatus status = validator.VerifyAuthenticode(tempFile);

        Assert.Equal(SignatureStatus.Unsigned, status);
    }

    [Fact]
    public async Task VerifyChecksumAsync_ValidatesSha256Correctly()
    {
        string tempFile = Path.Combine(_tempDir, "payload.bin");
        byte[] data = "driver-manager-checksum-test"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, data);

        string expected = Convert.ToHexString(SHA256.HashData(data));
        var validator = new AuthenticodeSignatureValidator();

        Assert.True(await validator.VerifyChecksumAsync(tempFile, expected));
        Assert.False(await validator.VerifyChecksumAsync(tempFile, new string('0', 64)));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
