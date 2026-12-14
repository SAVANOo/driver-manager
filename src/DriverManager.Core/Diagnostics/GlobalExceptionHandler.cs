using DriverManager.Core.Observability;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Tratamento global de exceções não observadas: registra o detalhe técnico no log
/// e devolve uma mensagem segura para o usuário (Rule 4.6).
/// </summary>
public static class GlobalExceptionHandler
{
    /// <summary>
    /// Executes the handle operation.
    /// </summary>
    public static string Handle(Exception exception, IAppLogger logger, string operation = "app.unhandled")
    {
        logger.Log(LogLevel.Error, operation, "Exceção não tratada capturada pelo handler global.", exception: exception);
        return UserErrorMapper.ToUserMessage(exception, "O aplicativo encontrou um problema");
    }
}
