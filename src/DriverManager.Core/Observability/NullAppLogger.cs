namespace DriverManager.Core.Observability;

/// <summary>
/// Implementação nula usada quando o logging ainda não foi configurado.
/// </summary>
public sealed class NullAppLogger : IAppLogger
{
    public static NullAppLogger Instance { get; } = new();

    private NullAppLogger()
    {
    }

    public void Log(
        LogLevel level,
        string operation,
        string message,
        IReadOnlyDictionary<string, object?>? data = null,
        Exception? exception = null)
    {
    }
}
