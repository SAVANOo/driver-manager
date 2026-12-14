namespace DriverManager.Core.System;

/// <summary>
/// Represents the process execution result record.
/// </summary>
/// <param name="ExitCode">The exit code value.</param>
/// <param name="StandardOutput">The standard output value.</param>
/// <param name="StandardError">The standard error value.</param>
/// <summary>
/// Represents the process execution result record.
/// </summary>
public sealed record ProcessExecutionResult(
    int ExitCode,
    string StandardOutput,
    string StandardError)
{
    /// <summary>
    /// Gets or sets the succeeded.
    /// </summary>
    public bool Succeeded => ExitCode == 0;
}
