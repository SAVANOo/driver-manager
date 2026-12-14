namespace DriverManager.Core.System;

/// <summary>
/// Abstraction for invoking external Windows tools such as winget.exe, pnputil.exe, and expand.exe.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Executes the run operation asynchronously.
    /// </summary>
    Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}
