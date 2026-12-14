namespace DriverManager.Core.Observability;

/// <summary>
/// Registro estruturado e serializável de uma operação do aplicativo.
/// </summary>
/// <param name="Timestamp">The timestamp value.</param>
/// <param name="Level">The level value.</param>
/// <param name="Operation">The operation value.</param>
/// <param name="Message">The message value.</param>
/// <param name="Data">The data value.</param>
/// <param name="ExceptionType">The exception type value.</param>
/// <param name="ExceptionMessage">The exception message value.</param>
public sealed record AppLogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Operation,
    string Message,
    IReadOnlyDictionary<string, object?>? Data,
    string? ExceptionType,
    string? ExceptionMessage);
