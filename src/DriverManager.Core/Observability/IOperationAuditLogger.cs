namespace DriverManager.Core.Observability;

/// <summary>
/// Contrato da trilha de auditoria de operações de escrita. Implementações devem
/// registrar apenas metadados seguros (sem segredos nem caminhos sensíveis).
/// </summary>
public interface IOperationAuditLogger
{
    void Record(OperationAuditEntry entry);
}
