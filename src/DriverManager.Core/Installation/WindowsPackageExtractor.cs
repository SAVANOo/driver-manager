using System.IO.Compression;
using DriverManager.Core.Observability;
using DriverManager.Core.Results;
using DriverManager.Core.System;

namespace DriverManager.Core.Installation;

/// <summary>
/// Extrai pacotes .zip (nativo) e .cab (via expand.exe) aplicando <see cref="ExtractionPolicy"/>:
/// limite de entradas/bytes, razão de compressão e proteção contra path traversal.
/// </summary>
public sealed class WindowsPackageExtractor : IPackageExtractor
{
    private readonly IProcessRunner _processRunner;
    private readonly ExtractionPolicy _policy;
    private readonly IAppLogger _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="WindowsPackageExtractor"/>.
    /// </summary>
    public WindowsPackageExtractor(
        IProcessRunner processRunner,
        ExtractionPolicy? policy = null,
        IAppLogger? logger = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _policy = policy ?? ExtractionPolicy.Default;
        _logger = logger ?? AmbientAppLogger.Instance;
    }

    /// <summary>
    /// Executes the extract and find inf files operation asynchronously.
    /// </summary>
    public async Task<IReadOnlyList<string>> ExtractAndFindInfFilesAsync(
        string packagePath,
        string extractDirectory,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(packagePath))
        {
            throw new FileNotFoundException("Pacote de driver não encontrado.", packagePath);
        }

        string ext = Path.GetExtension(packagePath);
        if (ext.Equals(".inf", StringComparison.OrdinalIgnoreCase))
        {
            return [packagePath];
        }

        Directory.CreateDirectory(extractDirectory);

        if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            ExtractZipSafely(packagePath, extractDirectory);
        }
        else if (ext.Equals(".cab", StringComparison.OrdinalIgnoreCase))
        {
            await ExtractCabAsync(packagePath, extractDirectory, cancellationToken);
            ValidateExtractedDirectory(extractDirectory);
        }
        else
        {
            throw new NotSupportedException($"Formato de pacote não suportado para extração automática: '{ext}'.");
        }

        string[] infFiles = Directory
            .GetFiles(extractDirectory, "*.inf", SearchOption.AllDirectories)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (infFiles.Length > _policy.MaxInfFiles)
        {
            throw new OperationException(
                ErrorCode.ExtractionTooManyInfFiles,
                $"Pacote rejeitado: contém {infFiles.Length} arquivos .inf (limite: {_policy.MaxInfFiles}).");
        }

        _logger.Log(
            LogLevel.Information,
            "extract.complete",
            "Pacote de driver extraido.",
            new Dictionary<string, object?>
            {
                ["format"] = ext,
                ["infCount"] = infFiles.Length
            });

        return infFiles;
    }

    private void ExtractZipSafely(string packagePath, string extractDirectory)
    {
        string rootFullPath = Path.GetFullPath(extractDirectory);
        string rootPrefix = rootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? rootFullPath
            : rootFullPath + Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(packagePath);

        if (archive.Entries.Count > _policy.MaxEntries)
        {
            throw new OperationException(
                ErrorCode.ExtractionTooManyEntries,
                $"Pacote rejeitado: {archive.Entries.Count} entradas excedem o limite de {_policy.MaxEntries}.");
        }

        long totalUncompressed = 0;
        long totalCompressed = 0;

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            totalUncompressed += entry.Length;
            totalCompressed += entry.CompressedLength;

            if (totalUncompressed > _policy.MaxTotalUncompressedBytes)
            {
                throw new OperationException(
                    ErrorCode.ExtractionSizeLimitExceeded,
                    $"Pacote rejeitado: conteúdo descompactado excede {_policy.MaxTotalUncompressedBytes} bytes.");
            }

            string targetPath = Path.GetFullPath(Path.Combine(rootFullPath, entry.FullName));
            if (!targetPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) &&
                !targetPath.Equals(rootFullPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new OperationException(
                    ErrorCode.ExtractionPathTraversal,
                    $"Pacote rejeitado: entrada '{entry.FullName}' tentaria escrever fora do diretório de extração.");
            }
        }

        if (totalCompressed > 0)
        {
            double ratio = totalUncompressed / (double)totalCompressed;
            if (ratio > _policy.MaxCompressionRatio)
            {
                throw new OperationException(
                    ErrorCode.ExtractionCompressionRatioExceeded,
                    $"Pacote rejeitado: razão de compressão {ratio:F0}x excede o limite de {_policy.MaxCompressionRatio:F0}x.");
            }
        }

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(Path.GetFullPath(Path.Combine(rootFullPath, entry.FullName)));
                continue;
            }

            string targetPath = Path.GetFullPath(Path.Combine(rootFullPath, entry.FullName));
            string? targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            entry.ExtractToFile(targetPath, overwrite: true);
        }
    }

    private async Task ExtractCabAsync(string packagePath, string extractDirectory, CancellationToken cancellationToken)
    {
        ProcessExecutionResult expandResult = await _processRunner.RunAsync(
            "expand.exe",
            $"\"{packagePath}\" -F:* \"{extractDirectory}\"",
            TimeSpan.FromMinutes(3),
            cancellationToken);

        if (!expandResult.Succeeded)
        {
            throw new OperationException(
                ErrorCode.ExtractionFailed,
                $"Falha ao extrair .cab '{packagePath}': {expandResult.StandardError} {expandResult.StandardOutput}".Trim());
        }
    }

    private void ValidateExtractedDirectory(string extractDirectory)
    {
        var files = Directory.GetFiles(extractDirectory, "*", SearchOption.AllDirectories);

        if (files.Length > _policy.MaxEntries)
        {
            throw new OperationException(
                ErrorCode.ExtractionTooManyEntries,
                $"Pacote rejeitado: {files.Length} arquivos extraídos excedem o limite de {_policy.MaxEntries}.");
        }

        long totalBytes = files.Sum(static f => new FileInfo(f).Length);
        if (totalBytes > _policy.MaxTotalUncompressedBytes)
        {
            throw new OperationException(
                ErrorCode.ExtractionSizeLimitExceeded,
                $"Pacote rejeitado: conteúdo extraído excede {_policy.MaxTotalUncompressedBytes} bytes.");
        }
    }
}
