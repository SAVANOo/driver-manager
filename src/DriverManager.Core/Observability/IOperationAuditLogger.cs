namespace DriverManager.Core.Observability;

/// <summary>
/// Contrato da trilha de auditoria de operações de escrita. Implementações devem
/// registrar apenas metadados seguros (sem segredos nem caminhos sensíveis).
/// </summary>
public interface IOperationAuditLogger
{
    /// <summary>
    /// Executes the record operation.
    /// </summary>
    void Record(OperationAuditEntry entry);
}
