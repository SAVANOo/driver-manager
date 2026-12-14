namespace DriverManager.Core.System;

/// <summary>
/// Manages the opt-in periodic scan task registered in Windows Task Scheduler.
/// </summary>
public interface IScheduledScanManager
{
    /// <summary>
    /// Returns whether the scheduled scan task is currently registered.
    /// </summary>
    bool IsEnabled();

    /// <summary>
    /// Creates or removes the scheduled scan task.
    /// </summary>
    Task SetEnabledAsync(
        bool enabled,
        string? executablePath = null,
        CancellationToken cancellationToken = default);
}
