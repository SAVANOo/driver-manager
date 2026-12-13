namespace DriverManager.Core.Observability;

/// <summary>
/// Ponto de acesso ambiente ao logger configurado na inicialização de cada host
/// (CLI ou Desktop). Antes da configuração, todas as chamadas são no-op.
/// </summary>
public static class AppLog
{
    private static IAppLogger _current = NullAppLogger.Instance;

    public static IAppLogger Current
    {
        get => _current;
        set => _current = value ?? NullAppLogger.Instance;
    }

    public static void Info(string operation, string message, IReadOnlyDictionary<string, object?>? data = null) =>
        _current.Log(LogLevel.Information, operation, message, data);

    public static void Warn(string operation, string message, IReadOnlyDictionary<string, object?>? data = null) =>
        _current.Log(LogLevel.Warning, operation, message, data);

    public static void Error(string operation, string message, Exception? exception = null, IReadOnlyDictionary<string, object?>? data = null) =>
        _current.Log(LogLevel.Error, operation, message, data, exception);

    public static void Debug(string operation, string message, IReadOnlyDictionary<string, object?>? data = null) =>
        _current.Log(LogLevel.Debug, operation, message, data);
}
