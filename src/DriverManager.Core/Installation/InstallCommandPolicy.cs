using System.Buffers;
using System.Text.RegularExpressions;
using DriverManager.Core.Results;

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

    /// <summary>
    /// Executes the validate operation.
    /// </summary>
    public static OperationResult<string> Validate(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return OperationResult.Failure<string>(ErrorCode.InstallCommandRejected, "comando vazio");
        }

        if (commandLine.AsSpan().IndexOfAny(ForbiddenCharacters) >= 0)
        {
            return OperationResult.Failure<string>(
                ErrorCode.InstallCommandRejected,
                "comando contém caracteres de shell não permitidos");
        }

        string[] tokens = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 4)
        {
            return OperationResult.Failure<string>(ErrorCode.InstallCommandRejected, "comando incompleto");
        }

        if (!AllowedExecutables.Contains(tokens[0]))
        {
            return OperationResult.Failure<string>(
                ErrorCode.InstallCommandRejected,
                $"executável '{tokens[0]}' não permitido (apenas winget)");
        }

        if (!AllowedVerbs.Contains(tokens[1]))
        {
            return OperationResult.Failure<string>(
                ErrorCode.InstallCommandRejected,
                $"verbo '{tokens[1]}' não permitido");
        }

        int idIndex = Array.FindIndex(tokens, static t => t.Equals("--id", StringComparison.OrdinalIgnoreCase));
        if (idIndex < 0 || idIndex + 1 >= tokens.Length)
        {
            return OperationResult.Failure<string>(ErrorCode.InstallCommandRejected, "comando sem --id");
        }

        if (!PackageIdPattern().IsMatch(tokens[idIndex + 1]))
        {
            return OperationResult.Failure<string>(
                ErrorCode.InstallCommandRejected,
                $"id de pacote inválido '{tokens[idIndex + 1]}'");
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
                return OperationResult.Failure<string>(
                    ErrorCode.InstallCommandRejected,
                    $"argumento posicional '{token}' não permitido");
            }

            if (!AllowedFlags.Contains(token))
            {
                return OperationResult.Failure<string>(
                    ErrorCode.InstallCommandRejected,
                    $"flag '{token}' não permitida");
            }
        }

        return OperationResult.Success<string>(commandLine);
    }

    /// <summary>
    /// Executes the try validate operation.
    /// </summary>
    public static bool TryValidate(string? commandLine, out string? reason)
    {
        OperationResult<string> result = Validate(commandLine);
        reason = result.Succeeded ? null : result.Message;
        return result.Succeeded;
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._+-]{1,120}$")]
    private static partial Regex PackageIdPattern();
}
