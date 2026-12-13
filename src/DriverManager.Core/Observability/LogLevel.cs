namespace DriverManager.Core.Observability;

/// <summary>
/// Severidade de um registro de log, ordenada do mais verboso ao mais crítico.
/// </summary>
public enum LogLevel
{
    Debug = 0,
    Information = 1,
    Warning = 2,
    Error = 3
}
