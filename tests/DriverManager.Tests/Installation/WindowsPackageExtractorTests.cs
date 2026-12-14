using System.IO.Compression;
using DriverManager.Core.Installation;
using DriverManager.Core.Results;
using DriverManager.Core.System;

namespace DriverManager.Tests.Installation;

public sealed class WindowsPackageExtractorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"dm-extract-{Guid.NewGuid():N}");

    public WindowsPackageExtractorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ExtractZip_FindsInfFiles()
    {
        string zipPath = CreateZip("normal.zip", ("driver/sample.inf", "[Version]\nSignature=\"$Windows NT$\"\n"));
        string extractDir = Path.Combine(_tempDir, "out");

        var extractor = new WindowsPackageExtractor(new ThrowingProcessRunner());
        IReadOnlyList<string> infFiles = await extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir);

        string inf = Assert.Single(infFiles);
        Assert.True(File.Exists(inf));
        Assert.Equal("sample.inf", Path.GetFileName(inf));
    }

    [Fact]
    public async Task ExtractZip_RejectsPathTraversalEntry()
    {
        string zipPath = CreateZip("slip.zip", ("../evil.inf", "pwned"));
        string extractDir = Path.Combine(_tempDir, "slip-out");

        var extractor = new WindowsPackageExtractor(new ThrowingProcessRunner());

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir));

        Assert.Equal(ErrorCode.ExtractionPathTraversal, error.ErrorCode);
        Assert.False(File.Exists(Path.Combine(_tempDir, "evil.inf")));
        Assert.False(File.Exists(Path.Combine(extractDir, "..", "evil.inf")));
    }

    [Fact]
    public async Task ExtractZip_RejectsTooManyEntries()
    {
        string zipPath = CreateZip(
            "many.zip",
            ("a.inf", "1"),
            ("b.inf", "2"),
            ("c.inf", "3"));
        string extractDir = Path.Combine(_tempDir, "many-out");

        var extractor = new WindowsPackageExtractor(
            new ThrowingProcessRunner(),
            ExtractionPolicy.Default with { MaxEntries = 2 });

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir));

        Assert.Equal(ErrorCode.ExtractionTooManyEntries, error.ErrorCode);
    }

    [Fact]
    public async Task ExtractZip_RejectsExcessiveUncompressedSize()
    {
        string zipPath = CreateZip("large.zip", ("driver.inf", new string('A', 4096)));
        string extractDir = Path.Combine(_tempDir, "large-out");

        var extractor = new WindowsPackageExtractor(
            new ThrowingProcessRunner(),
            ExtractionPolicy.Default with { MaxTotalUncompressedBytes = 1024 });

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir));

        Assert.Equal(ErrorCode.ExtractionSizeLimitExceeded, error.ErrorCode);
    }

    [Fact]
    public async Task ExtractZip_RejectsHighCompressionRatio()
    {
        string zipPath = CreateZip("bomb.zip", ("driver.inf", new string('\0', 512 * 1024)));
        string extractDir = Path.Combine(_tempDir, "bomb-out");

        var extractor = new WindowsPackageExtractor(
            new ThrowingProcessRunner(),
            ExtractionPolicy.Default with { MaxCompressionRatio = 2 });

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir));

        Assert.Equal(ErrorCode.ExtractionCompressionRatioExceeded, error.ErrorCode);
    }

    [Fact]
    public async Task ExtractZip_RejectsTooManyInfFiles()
    {
        string zipPath = CreateZip("infs.zip", ("a.inf", "1"), ("b.inf", "2"));
        string extractDir = Path.Combine(_tempDir, "infs-out");

        var extractor = new WindowsPackageExtractor(
            new ThrowingProcessRunner(),
            ExtractionPolicy.Default with { MaxInfFiles = 1 });

        OperationException error = await Assert.ThrowsAsync<OperationException>(() =>
            extractor.ExtractAndFindInfFilesAsync(zipPath, extractDir));

        Assert.Equal(ErrorCode.ExtractionTooManyInfFiles, error.ErrorCode);
    }

    [Fact]
    public async Task ExtractInfFile_ReturnsDirectlyWithoutExtraction()
    {
        string infPath = Path.Combine(_tempDir, "local.inf");
        await File.WriteAllTextAsync(infPath, "[Version]");

        var extractor = new WindowsPackageExtractor(new ThrowingProcessRunner());
        IReadOnlyList<string> infFiles = await extractor.ExtractAndFindInfFilesAsync(infPath, Path.Combine(_tempDir, "unused"));

        Assert.Equal([infPath], infFiles);
    }

    [Fact]
    public async Task Extract_UnsupportedFormat_Throws()
    {
        string packagePath = Path.Combine(_tempDir, "package.exe");
        await File.WriteAllTextAsync(packagePath, "x");

        var extractor = new WindowsPackageExtractor(new ThrowingProcessRunner());

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            extractor.ExtractAndFindInfFilesAsync(packagePath, Path.Combine(_tempDir, "exe-out")));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private string CreateZip(string fileName, params (string Name, string Content)[] entries)
    {
        string zipPath = Path.Combine(_tempDir, fileName);
        using var stream = File.Create(zipPath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

        foreach ((string name, string content) in entries)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name);
            using StreamWriter writer = new(entry.Open());
            writer.Write(content);
        }

        return zipPath;
    }

    private sealed class ThrowingProcessRunner : IProcessRunner
    {
        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Processo externo não deveria ser invocado neste teste.");
    }
}
