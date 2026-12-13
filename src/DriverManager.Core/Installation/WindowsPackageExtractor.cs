using System.IO.Compression;
using DriverManager.Core.Observability;
using DriverManager.Core.System;

namespace DriverManager.Core.Installation;

/// <summary>
/// Extracts .zip (built-in) and .cab (via expand.exe) driver packages and enumerates .inf files.
/// </summary>
public sealed class WindowsPackageExtractor : IPackageExtractor
{
    private readonly IProcessRunner _processRunner;
    private readonly IAppLogger _logger;

    public WindowsPackageExtractor(IProcessRunner processRunner, IAppLogger? logger = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _logger = logger ?? AmbientAppLogger.Instance;
    }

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
            ZipFile.ExtractToDirectory(packagePath, extractDirectory, overwriteFiles: true);
        }
        else if (ext.Equals(".cab", StringComparison.OrdinalIgnoreCase))
        {
            ProcessExecutionResult expandResult = await _processRunner.RunAsync(
                "expand.exe",
                $"\"{packagePath}\" -F:* \"{extractDirectory}\"",
                TimeSpan.FromMinutes(3),
                cancellationToken);

            if (!expandResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Falha ao extrair .cab '{packagePath}': {expandResult.StandardError} {expandResult.StandardOutput}".Trim());
            }
        }
        else
        {
            throw new NotSupportedException($"Formato de pacote não suportado para extração automática: '{ext}'.");
        }

        string[] infFiles = Directory
            .GetFiles(extractDirectory, "*.inf", SearchOption.AllDirectories)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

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
}
