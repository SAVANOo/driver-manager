namespace DriverManager.Core.Observability;

/// <summary>
/// Severidade de um registro de log, ordenada do mais verboso ao mais crítico.
/// </summary>
public enum LogLevel
{
    /// <summary>
    /// Represents the debug value.
    /// </summary>
    Debug = 0,
    /// <summary>
    /// Represents the information value.
    /// </summary>
    Information = 1,
    /// <summary>
    /// Represents the warning value.
    /// </summary>
    Warning = 2,
    /// <summary>
    /// Represents the error value.
    /// </summary>
    Error = 3
}
