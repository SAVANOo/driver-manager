namespace DriverManager.Core.Observability;

/// <summary>
/// Implementação nula usada quando o logging ainda não foi configurado.
/// </summary>
public sealed class NullAppLogger : IAppLogger
{
    /// <summary>
    /// Gets or sets the instance.
    /// </summary>
    public static NullAppLogger Instance { get; } = new();

    private NullAppLogger()
    {
    }

    /// <summary>
    /// Executes the log operation.
    /// </summary>
    public void Log(
        LogLevel level,
        string operation,
        string message,
        IReadOnlyDictionary<string, object?>? data = null,
        Exception? exception = null)
    {
    }
}
