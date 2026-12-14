using System.Globalization;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Implementação neutra que devolve a própria chave (usada em testes e como
/// fallback quando não há provedor de recursos).
/// </summary>
public sealed class KeyStringProvider : IStringProvider
{
    /// <summary>
    /// Gets or sets the instance.
    /// </summary>
    public static KeyStringProvider Instance { get; } = new();

    private KeyStringProvider()
    {
    }

    /// <summary>
    /// Executes the text operation.
    /// </summary>
    public string Text(string key) => key;

    /// <summary>
    /// Executes the format text operation.
    /// </summary>
    public string FormatText(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, key, args);
}
