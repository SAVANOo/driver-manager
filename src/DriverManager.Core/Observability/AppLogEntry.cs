namespace DriverManager.Core.Observability;

/// <summary>
/// Registro estruturado e serializável de uma operação do aplicativo.
/// </summary>
public sealed record AppLogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Operation,
    string Message,
    IReadOnlyDictionary<string, object?>? Data,
    string? ExceptionType,
    string? ExceptionMessage);
