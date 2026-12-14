namespace DriverManager.Core.Observability;

/// <summary>
/// Logger que delega para <see cref="AppLog.Current"/>, permitindo que componentes
/// usem logging sem acoplar construtores quando o host já configurou o logger.
/// </summary>
public sealed class AmbientAppLogger : IAppLogger
{
    /// <summary>
    /// Gets or sets the instance.
    /// </summary>
    public static AmbientAppLogger Instance { get; } = new();

    private AmbientAppLogger()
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
        Exception? exception = null) =>
        AppLog.Current.Log(level, operation, message, data, exception);
}
