namespace DriverManager.Core.System;

/// <summary>
/// Builds the deterministic <c>schtasks.exe</c> arguments used for the opt-in
/// periodic verification task (weekly, Sunday at 10:00, current user, no elevation).
/// </summary>
public static class ScheduledScanTask
{
    /// <summary>
    /// Name of the Windows Task Scheduler task created by the app.
    /// </summary>
    public const string TaskName = "DriverManager-ScheduledScan";

    /// <summary>
    /// Command-line switch handled by the desktop executable to run a silent scan.
    /// </summary>
    public const string ScanArgument = "--scheduled-scan";

    /// <summary>
    /// Human-readable schedule description used in docs and audit logs.
    /// </summary>
    public const string ScheduleDescription = "semanalmente (domingo, 10:00)";

    /// <summary>
    /// Builds the task action command line (quoted executable plus silent scan switch).
    /// </summary>
    public static string BuildActionCommand(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new ArgumentException("O caminho do executável agendado não pode ser vazio.", nameof(executablePath));
        }

        string path = executablePath.Trim();
        if (path.Contains('"', StringComparison.Ordinal))
        {
            throw new ArgumentException("O caminho do executável agendado contém aspas inválidas.", nameof(executablePath));
        }

        return $"\"{path}\" {ScanArgument}";
    }

    /// <summary>
    /// Builds <c>schtasks /Create</c> arguments for the weekly scheduled scan task.
    /// </summary>
    public static string BuildCreateArguments(string executablePath)
    {
        string action = BuildActionCommand(executablePath).Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"/Create /TN \"{TaskName}\" /TR \"{action}\" /SC WEEKLY /D SUN /ST 10:00 /F";
    }

    /// <summary>
    /// Builds <c>schtasks /Delete</c> arguments for the scheduled scan task.
    /// </summary>
    public static string BuildDeleteArguments() => $"/Delete /TN \"{TaskName}\" /F";

    /// <summary>
    /// Builds <c>schtasks /Query</c> arguments for the scheduled scan task.
    /// </summary>
    public static string BuildQueryArguments() => $"/Query /TN \"{TaskName}\"";
}
