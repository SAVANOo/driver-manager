using DriverManager.Core.System;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Verifica as fontes de fallback da interface Windows (Segoe UI e Consolas)
/// no diretório de fontes do sistema, sem instalar ou alterar nada.
/// </summary>
public sealed class SystemFontDoctorProbe : IDoctorFontProbe
{
    private static readonly (string Label, string FileName)[] RequiredFonts =
    [
        ("Segoe UI", "segoeui.ttf"),
        ("Consolas", "consola.ttf")
    ];

    private readonly string _fontsDirectory;

    /// <summary>
    /// Initializes a new instance of <see cref="SystemFontDoctorProbe"/>.
    /// </summary>
    public SystemFontDoctorProbe(string? fontsDirectory = null)
    {
        _fontsDirectory = string.IsNullOrWhiteSpace(fontsDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.Fonts)
            : fontsDirectory;
    }

    /// <summary>
    /// Executes the check operation.
    /// </summary>
    public DoctorCheckResult Check()
    {
        var missing = new List<string>();
        foreach ((string label, string fileName) in RequiredFonts)
        {
            if (!File.Exists(Path.Combine(_fontsDirectory, fileName)))
            {
                missing.Add(label);
            }
        }

        var details = new Dictionary<string, string>
        {
            ["available"] = string.Join(", ", RequiredFonts.Select(static f => f.Label).Where(label => !missing.Contains(label))),
            ["missing"] = string.Join(", ", missing)
        };

        if (missing.Count == 0)
        {
            return new DoctorCheckResult(DoctorStatus.Ok, "Fontes de interface e fallback disponíveis.", details);
        }

        return new DoctorCheckResult(
            DoctorStatus.Warning,
            $"Fontes ausentes: {string.Join(", ", missing)}.",
            details);
    }
}
