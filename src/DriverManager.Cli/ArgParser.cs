using DriverManager.Core.Results;

namespace DriverManager.Cli;

/// <summary>
/// Resultado do parsing de argumentos de um comando: flags, opções com valor,
/// posicionais e erro/help. Erros são mensagens curtas; o comando decide como
/// exibi-las.
/// </summary>
internal sealed class ParsedArgs
{
    public bool ShowHelp { get; init; }

    public string? Error { get; init; }

    public ErrorCode ErrorCode { get; init; } = ErrorCode.None;

    public bool Succeeded => Error is null;

    public IReadOnlyList<string> Positionals { get; init; } = [];

    public IReadOnlySet<string> Flags { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public bool HasFlag(string name) => Flags.Contains(name);

    public string? GetValue(string name) => Values.TryGetValue(name, out string? value) ? value : null;

    public string? GetPositional(int index) => index < Positionals.Count ? Positionals[index] : null;

    public bool TryGetPositiveInt(string name, out int value)
    {
        value = 0;
        string? raw = GetValue(name);
        return raw is not null && int.TryParse(raw, out value) && value > 0;
    }
}

/// <summary>
/// Parser único de argumentos da CLI. Cada comando declara apenas seus conjuntos
/// de flags e opções com valor; o comportamento (help, erro de opção desconhecida,
/// valor ausente) é idêntico em todos os comandos.
/// </summary>
internal static class ArgParser
{
    public static ParsedArgs Parse(
        IReadOnlyList<string> args,
        IEnumerable<string> flags,
        IEnumerable<string> valued)
    {
        var flagSet = new HashSet<string>(flags, StringComparer.OrdinalIgnoreCase);
        var valueSet = new HashSet<string>(valued, StringComparer.OrdinalIgnoreCase);
        var parsedFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var parsedValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var positionals = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string token = args[i];

            if (IsHelp(token))
            {
                return new ParsedArgs { ShowHelp = true };
            }

            if (!token.StartsWith('-'))
            {
                positionals.Add(token);
                continue;
            }

            string name = token;
            string? inlineValue = null;
            int equalsIndex = token.IndexOf('=');
            if (equalsIndex > 0)
            {
                name = token[..equalsIndex];
                inlineValue = token[(equalsIndex + 1)..];
            }

            if (flagSet.Contains(name))
            {
                parsedFlags.Add(name);
                continue;
            }

            if (valueSet.Contains(name))
            {
                if (inlineValue is not null)
                {
                    parsedValues[name] = inlineValue;
                }
                else if (i + 1 < args.Count)
                {
                    parsedValues[name] = args[++i];
                }
                else
                {
                    return Error(ErrorCode.CliMissingValue, $"A opção '{name}' exige um valor.");
                }

                continue;
            }

            return Error(ErrorCode.CliUnknownOption, $"Opção desconhecida: '{name}'.");
        }

        return new ParsedArgs
        {
            Positionals = positionals,
            Flags = parsedFlags,
            Values = parsedValues
        };
    }

    public static ParsedArgs Error(ErrorCode errorCode, string message) =>
        new() { Error = message, ErrorCode = errorCode };

    private static bool IsHelp(string token) =>
        token is "-h" or "--help" or "help";
}
