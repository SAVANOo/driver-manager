namespace DriverManager.Core.Observability;

/// <summary>
/// Registro imutável de uma operação de escrita para a trilha de auditoria append-only.
/// </summary>
public sealed record OperationAuditEntry(
    DateTimeOffset Timestamp,
    string CorrelationId,
    string Operation,
    string Result,
    string Version,
    IReadOnlyDictionary<string, object?>? Data);
