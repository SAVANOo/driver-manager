using DriverManager.Core.Observability;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Converte exceções em mensagens seguras para o usuário (Rule 4.6): nunca expõe
/// stack trace, caminhos internos ou mensagem crua do sistema. O detalhe técnico
/// vai para o log estruturado.
/// </summary>
public static class UserErrorMapper
{
    /// <summary>
    /// Holds the log hint value.
    /// </summary>
    public const string LogHint = "Detalhes técnicos foram registrados no log do aplicativo.";

    /// <summary>
    /// Executes the to user message operation.
    /// </summary>
    public static string ToUserMessage(Exception exception, string operation)
    {
        ArgumentNullException.ThrowIfNull(exception);

        string reason = exception switch
        {
            UnauthorizedAccessException => "acesso negado pelo sistema",
            global::System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } => "a elevação (UAC) foi cancelada",
            TimeoutException => "a operação excedeu o tempo limite",
            OperationCanceledException => "a operação foi cancelada",
            FileNotFoundException or DirectoryNotFoundException => "um arquivo ou diretório necessário não foi encontrado",
            IOException => "houve uma falha de leitura/escrita no disco",
            InvalidOperationException => "o estado do sistema não permitiu concluir a operação",
            _ => "ocorreu um erro inesperado"
        };

        return $"{operation}: {reason}. {LogHint}";
    }

    /// <summary>
    /// Executes the to user message operation.
    /// </summary>
    public static string ToUserMessage(Exception exception, string operation, IAppLogger logger)
    {
        logger.Log(LogLevel.Error, $"ui.error.{operation}", $"Falha em {operation}.", exception: exception);
        return ToUserMessage(exception, operation);
    }
}
