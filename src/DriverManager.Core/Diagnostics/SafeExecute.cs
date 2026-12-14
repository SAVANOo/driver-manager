using DriverManager.Core.Observability;

namespace DriverManager.Core.Diagnostics;

/// <summary>
/// Executa ações assíncronas de UI sem deixar exceções escaparem de handlers:
/// toda falha é registrada pelo <see cref="GlobalExceptionHandler"/> e entregue
/// como mensagem segura ao callback opcional (Rule 4.6 / ARCH-09).
/// </summary>
public static class SafeExecute
{
    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    public static async Task RunAsync(
        Func<Task> action,
        IAppLogger logger,
        string operation = "app.ui",
        Action<string>? onError = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(logger);

        try
        {
            await action();
        }
        catch (Exception exception)
        {
            string message = GlobalExceptionHandler.Handle(exception, logger, operation);
            onError?.Invoke(message);
        }
    }
}
