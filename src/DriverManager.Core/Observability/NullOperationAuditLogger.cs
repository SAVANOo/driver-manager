namespace DriverManager.Core.Observability;

/// <summary>
/// Implementação nula usada quando a auditoria ainda não foi configurada.
/// </summary>
public sealed class NullOperationAuditLogger : IOperationAuditLogger
{
    public static NullOperationAuditLogger Instance { get; } = new();

    private NullOperationAuditLogger()
    {
    }

    public void Record(OperationAuditEntry entry)
    {
    }
}
