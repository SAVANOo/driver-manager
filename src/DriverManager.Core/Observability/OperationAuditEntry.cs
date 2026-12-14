namespace DriverManager.Core.Observability;

/// <summary>
/// Registro imutável de uma operação de escrita para a trilha de auditoria append-only.
/// </summary>
/// <param name="Timestamp">The timestamp value.</param>
/// <param name="CorrelationId">The correlation id value.</param>
/// <param name="Operation">The operation value.</param>
/// <param name="Result">The result value.</param>
/// <param name="Version">The version value.</param>
/// <param name="Data">The data value.</param>
public sealed record OperationAuditEntry(
    DateTimeOffset Timestamp,
    string CorrelationId,
    string Operation,
    string Result,
    string Version,
    IReadOnlyDictionary<string, object?>? Data);
