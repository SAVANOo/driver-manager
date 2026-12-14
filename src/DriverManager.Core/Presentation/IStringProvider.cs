using System.Globalization;

namespace DriverManager.Core.Presentation;

/// <summary>
/// Fornece textos de apresentação para a camada de ViewModel sem acoplá-la a WPF.
/// No app desktop, a implementação lê os recursos de <c>Themes/Strings.xaml</c>.
/// </summary>
public interface IStringProvider
{
    /// <summary>
    /// Executes the text operation.
    /// </summary>
    string Text(string key);

    /// <summary>
    /// Executes the format text operation.
    /// </summary>
    string FormatText(string key, params object?[] args);
}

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
