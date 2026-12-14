using DriverManager.Core.Observability;

namespace DriverManager.Core.System;

/// <summary>
/// Registers or removes the opt-in periodic scan task using Windows Task Scheduler
/// through <c>schtasks.exe</c> (no COM, no administrator elevation required for the current user).
/// </summary>
public sealed class WindowsTaskSchedulerScanManager : IScheduledScanManager
{
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MutationTimeout = TimeSpan.FromSeconds(20);

    private readonly IProcessRunner _processRunner;
    private readonly string _schtasksPath;

    /// <summary>
    /// Initializes a new instance of <see cref="WindowsTaskSchedulerScanManager"/>.
    /// </summary>
    public WindowsTaskSchedulerScanManager(IProcessRunner processRunner, string? schtasksPath = null)
    {
        _processRunner = processRunner ?? throw new ArgumentNullException(nameof(processRunner));
        _schtasksPath = string.IsNullOrWhiteSpace(schtasksPath) ? "schtasks.exe" : schtasksPath;
    }

    /// <summary>
    /// Returns whether the scheduled scan task is currently registered.
    /// </summary>
    public bool IsEnabled()
    {
        try
        {
            ProcessExecutionResult result = _processRunner
                .RunAsync(_schtasksPath, ScheduledScanTask.BuildQueryArguments(), QueryTimeout)
                .GetAwaiter()
                .GetResult();
            return result.Succeeded;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            AppLog.Current.Log(
                LogLevel.Warning,
                "schedule.query",
                "Falha ao consultar tarefa agendada; tratando como desabilitada.",
                new Dictionary<string, object?> { ["task"] = ScheduledScanTask.TaskName },
                ex);
            return false;
        }
    }

    /// <summary>
    /// Creates or removes the scheduled scan task.
    /// </summary>
    public async Task SetEnabledAsync(
        bool enabled,
        string? executablePath = null,
        CancellationToken cancellationToken = default)
    {
        string arguments;
        if (enabled)
        {
            string? executable = executablePath ?? Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable))
            {
                throw new InvalidOperationException("Não foi possível determinar o executável para a tarefa agendada.");
            }

            arguments = ScheduledScanTask.BuildCreateArguments(executable);
        }
        else
        {
            arguments = ScheduledScanTask.BuildDeleteArguments();
        }

        ProcessExecutionResult result = await _processRunner.RunAsync(
            _schtasksPath,
            arguments,
            MutationTimeout,
            cancellationToken);

        if (!result.Succeeded)
        {
            OperationAudit.Record(
                "schedule.set",
                "failed",
                new Dictionary<string, object?>
                {
                    ["enabled"] = enabled,
                    ["task"] = ScheduledScanTask.TaskName,
                    ["exitCode"] = result.ExitCode
                });
            string detail = string.IsNullOrWhiteSpace(result.StandardError)
                ? $"exit code {result.ExitCode}"
                : result.StandardError.Trim();
            throw new InvalidOperationException(
                $"Falha ao {(enabled ? "criar" : "remover")} a tarefa agendada '{ScheduledScanTask.TaskName}': {detail}");
        }

        OperationAudit.Record(
            "schedule.set",
            "success",
            new Dictionary<string, object?>
            {
                ["enabled"] = enabled,
                ["task"] = ScheduledScanTask.TaskName,
                ["schedule"] = ScheduledScanTask.ScheduleDescription
            });
    }
}
