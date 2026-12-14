namespace DriverManager.Core.Observability;

/// <summary>
/// Contrato de logging estruturado do núcleo. Implementações nunca devem registrar
/// segredos, credenciais ou conteúdo integral de pacotes.
/// </summary>
public interface IAppLogger
{
    /// <summary>
    /// Executes the log operation.
    /// </summary>
    void Log(
        LogLevel level,
        string operation,
        string message,
        IReadOnlyDictionary<string, object?>? data = null,
        Exception? exception = null);
}
