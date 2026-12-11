namespace DriverManager.Core.System;

public sealed record ProcessExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>
/// Abstraction for invoking external Windows tools such as winget.exe, pnputil.exe, and expand.exe.
/// </summary>
public interface IProcessRunner
{
    Task<ProcessExecutionResult> RunAsync(
        string fileName,
        string arguments,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null);
}
