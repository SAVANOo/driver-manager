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
