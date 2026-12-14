using System.Reflection;

namespace DriverManager.Core;

/// <summary>
/// Versão única do aplicativo, propagada por <c>Directory.Build.props</c> para todos os assemblies.
/// É a fonte consumida pela CLI (<c>--version</c>), pelo badge da UI e validada contra <c>savano.app.json</c>.
/// </summary>
public static class AppVersion
{
    /// <summary>
    /// Gets or sets the value.
    /// </summary>
    public static string Value { get; } = Resolve();

    /// <summary>
    /// Gets or sets the cli text.
    /// </summary>
    public static string CliText => $"driver-manager {Value}";

    /// <summary>
    /// Gets or sets the desktop badge.
    /// </summary>
    public static string DesktopBadge => $"v{Value} · Desktop";

    private static string Resolve()
    {
        Assembly assembly = typeof(AppVersion).Assembly;
        string? informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        string version = !string.IsNullOrWhiteSpace(informational)
            ? informational.Split('+', 2)[0]
            : assembly.GetName().Version?.ToString(3) ?? "unknown";

        return version;
    }
}
