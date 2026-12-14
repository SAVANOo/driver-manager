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
