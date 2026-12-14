namespace DriverManager.Core.Observability;

/// <summary>
/// Implementação nula usada quando a auditoria ainda não foi configurada.
/// </summary>
public sealed class NullOperationAuditLogger : IOperationAuditLogger
{
    /// <summary>
    /// Gets or sets the instance.
    /// </summary>
    public static NullOperationAuditLogger Instance { get; } = new();

    private NullOperationAuditLogger()
    {
    }

    /// <summary>
    /// Executes the record operation.
    /// </summary>
    public void Record(OperationAuditEntry entry)
    {
    }
}
