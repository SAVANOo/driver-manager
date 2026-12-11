using System.IO.Compression;
using DriverManager.Core.System;

namespace DriverManager.Core.Installation;

/// <summary>
/// Extracts .zip (built-in) and .cab (via expand.exe) driver packages and enumerates .inf files.
/// </summary>
public sealed class WindowsPackageExtractor : IPackageExtractor
{
    private readonly IProcessRunner _processRunner;

    public WindowsPackageExtractor(IProcessRunner processRunner)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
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
                cancellationToken,
                TimeSpan.FromMinutes(3));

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

        return Directory
            .GetFiles(extractDirectory, "*.inf", SearchOption.AllDirectories)
            .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
