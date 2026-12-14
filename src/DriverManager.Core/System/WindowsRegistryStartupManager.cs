using DriverManager.Core.Observability;
using Microsoft.Win32;

namespace DriverManager.Core.System;

/// <summary>
/// Registers or removes DriverManager in HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// </summary>
public sealed class WindowsRegistryStartupManager : IStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DriverManager";

    /// <summary>
    /// Executes the is enabled operation.
    /// </summary>
    public bool IsEnabled()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
    }

    /// <summary>
    /// Executes the set enabled operation.
    /// </summary>
    public void SetEnabled(bool enabled, string? executablePath = null)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (key is null)
        {
            return;
        }

        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            OperationAudit.Record(
                "startup.set",
                "success",
                new Dictionary<string, object?> { ["enabled"] = false });
            return;
        }

        string? exe = executablePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe))
        {
            return;
        }

        key.SetValue(ValueName, $"\"{exe}\" --minimized", RegistryValueKind.String);
        OperationAudit.Record(
            "startup.set",
            "success",
            new Dictionary<string, object?> { ["enabled"] = true });
    }
}
