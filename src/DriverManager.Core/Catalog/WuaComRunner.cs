using DriverManager.Core.Results;

namespace DriverManager.Core.Catalog;

/// <summary>
/// Executa chamadas ao Windows Update Agent (COM) em thread dedicada com apartment
/// STA, timeout e conversão de qualquer falha em <see cref="WuaComException"/>.
/// </summary>
public static class WuaComRunner
{
    /// <summary>
    /// Holds the default timeout value.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    public static async Task<T> RunAsync<T>(
        Func<T> operation,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        TimeSpan effectiveTimeout = timeout ?? DefaultTimeout;
        if (effectiveTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "O timeout da chamada WUA deve ser positivo.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.TrySetResult(operation());
            }
            catch (Exception ex)
            {
                completion.TrySetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "DriverManager.WUA.COM"
        };

        if (OperatingSystem.IsWindows())
        {
            thread.SetApartmentState(ApartmentState.STA);
        }

        thread.Start();

        try
        {
            return await completion.Task
                .WaitAsync(effectiveTimeout, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            throw new WuaComException(
                ErrorCode.WuaComTimeout,
                $"Windows Update Agent (COM) excedeu o timeout de {effectiveTimeout.TotalSeconds:0.#}s.",
                ex);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WuaComException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new WuaComException(
                ErrorCode.WuaComFailure,
                $"Falha na chamada COM do Windows Update Agent: {ex.Message}",
                ex);
        }
    }

    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    public static Task<T> RunAsync<T>(Func<T> operation, CancellationToken cancellationToken) =>
        RunAsync(operation, DefaultTimeout, cancellationToken);
}
