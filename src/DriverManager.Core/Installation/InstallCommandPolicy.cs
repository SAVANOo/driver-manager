using System.Buffers;
using System.Text.RegularExpressions;

namespace DriverManager.Core.Installation;

/// <summary>
/// Valida comandos de instalação antes de executá-los. Apenas o gerenciador de pacotes
/// oficial (<c>winget</c>) com verbos e flags conhecidos é permitido; qualquer
/// metacaractere de shell ou executável arbitrário é rejeitado (fail-closed).
/// </summary>
public static partial class InstallCommandPolicy
{
    private static readonly HashSet<string> AllowedExecutables = new(StringComparer.OrdinalIgnoreCase)
    {
        "winget",
        "winget.exe"
    };

    private static readonly HashSet<string> AllowedVerbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "install",
        "upgrade"
    };

    private static readonly HashSet<string> AllowedFlags = new(StringComparer.OrdinalIgnoreCase)
    {
        "--exact",
        "--silent",
        "--accept-package-agreements",
        "--accept-source-agreements",
        "--disable-interactivity"
    };

    private static readonly SearchValues<char> ForbiddenCharacters = SearchValues.Create("&|;<>^\"'`%!\r\n()");

    public static bool TryValidate(string? commandLine, out string? reason)
    {
        reason = null;

        if (string.IsNullOrWhiteSpace(commandLine))
        {
            reason = "comando vazio";
            return false;
        }

        if (commandLine.AsSpan().IndexOfAny(ForbiddenCharacters) >= 0)
        {
            reason = "comando contém caracteres de shell não permitidos";
            return false;
        }

        string[] tokens = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 4)
        {
            reason = "comando incompleto";
            return false;
        }

        if (!AllowedExecutables.Contains(tokens[0]))
        {
            reason = $"executável '{tokens[0]}' não permitido (apenas winget)";
            return false;
        }

        if (!AllowedVerbs.Contains(tokens[1]))
        {
            reason = $"verbo '{tokens[1]}' não permitido";
            return false;
        }

        int idIndex = Array.FindIndex(tokens, static t => t.Equals("--id", StringComparison.OrdinalIgnoreCase));
        if (idIndex < 0 || idIndex + 1 >= tokens.Length)
        {
            reason = "comando sem --id";
            return false;
        }

        if (!PackageIdPattern().IsMatch(tokens[idIndex + 1]))
        {
            reason = $"id de pacote inválido '{tokens[idIndex + 1]}'";
            return false;
        }

        for (int i = 2; i < tokens.Length; i++)
        {
            string token = tokens[i];

            if (i == idIndex + 1 || token.Equals("--id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                reason = $"argumento posicional '{token}' não permitido";
                return false;
            }

            if (!AllowedFlags.Contains(token))
            {
                reason = $"flag '{token}' não permitida";
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._+-]{1,120}$")]
    private static partial Regex PackageIdPattern();
}
