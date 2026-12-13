using DriverManager.Core.Presentation;

namespace DriverManager.Desktop;

/// <summary>
/// Faz a ponte entre o Core (apresentação) e os recursos de string do WPF.
/// </summary>
internal sealed class ResourceStringProvider : IStringProvider
{
    public static ResourceStringProvider Instance { get; } = new();

    public string Text(string key) => Strings.Get(key);

    public string FormatText(string key, params object?[] args) => Strings.Format(key, args);
}
