using System.Reflection;

namespace DriverManager.Core;

/// <summary>
/// Versão única do aplicativo, propagada por <c>Directory.Build.props</c> para todos os assemblies.
/// É a fonte consumida pela CLI (<c>--version</c>), pelo badge da UI e validada contra <c>savano.app.json</c>.
/// </summary>
public static class AppVersion
{
    public static string Value { get; } = Resolve();

    public static string CliText => $"driver-manager {Value}";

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
