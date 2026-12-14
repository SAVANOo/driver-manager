using System.Security.Cryptography;
using DriverManager.Core.Diagnostics;
using DriverManager.Core.Models;
using DriverManager.Core.Security;

namespace DriverManager.Tests.Diagnostics;

public sealed class SelfBinaryDoctorProbeTests : IDisposable
{
    private readonly string _tempDir;

    public SelfBinaryDoctorProbeTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"dm-binary-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task InspectAsync_UnsignedTempFile_ComputesSha256AndReportsUnsigned()
    {
        string tempFile = Path.Combine(_tempDir, "app.bin");
        byte[] payload = "driver-manager-self-binary-test"u8.ToArray();
        await File.WriteAllBytesAsync(tempFile, payload);
        string expectedHash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

        var probe = new SelfBinaryDoctorProbe(tempFile);

        DoctorBinaryResult result = await probe.InspectAsync();

        Assert.Equal(tempFile, result.Path);
        Assert.Equal(expectedHash, result.Sha256);
        Assert.Equal(nameof(SignatureStatus.Unsigned), result.AuthenticodeStatus);
        Assert.Equal(DoctorStatus.Warning, result.Status);
    }

    [Fact]
    public async Task InspectAsync_MissingFile_ReturnsError()
    {
        string missing = Path.Combine(_tempDir, "missing.exe");
        var probe = new SelfBinaryDoctorProbe(missing);

        DoctorBinaryResult result = await probe.InspectAsync();

        Assert.Equal(DoctorStatus.Error, result.Status);
        Assert.Equal(nameof(SignatureStatus.Unknown), result.AuthenticodeStatus);
        Assert.Equal(string.Empty, result.Sha256);
    }

    [Fact]
    public async Task InspectAsync_SignedWindowsBinary_ReportsValidSignature()
    {
        string dotnetPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "dotnet",
            "dotnet.exe");
        if (!File.Exists(dotnetPath))
        {
            return;
        }

        var probe = new SelfBinaryDoctorProbe(dotnetPath, new AuthenticodeSignatureValidator());

        DoctorBinaryResult result = await probe.InspectAsync();

        Assert.Equal(nameof(SignatureStatus.Valid), result.AuthenticodeStatus);
        Assert.Equal(DoctorStatus.Ok, result.Status);
        Assert.Equal(64, result.Sha256.Length);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
