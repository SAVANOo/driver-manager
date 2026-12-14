using System.Xml.Linq;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante o fallback tipográfico declarado (TYPE-05) e a declaração de DPI
/// awareness por monitor no manifesto do Desktop.
/// </summary>
public sealed class TypographyFallbackTests
{
    [Fact]
    public void ControlsXaml_DeclaresUiAndMonoFallbackChains()
    {
        XDocument document = XDocument.Load(Path.Combine(DesktopDirectory(), "Themes", "Controls.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";

        Dictionary<string, string> fonts = document.Root!
            .Elements()
            .Where(static element => element.Name.LocalName == "FontFamily")
            .ToDictionary(
                element => element.Attribute(x + "Key")!.Value,
                element => element.Value.Trim(),
                StringComparer.Ordinal);

        Assert.Contains("Assets/Fonts/#Geist", fonts["UiFont"], StringComparison.Ordinal);
        Assert.Contains("Segoe UI Variable", fonts["UiFont"], StringComparison.Ordinal);
        Assert.EndsWith("Segoe UI", fonts["UiFont"], StringComparison.Ordinal);

        Assert.Contains("Assets/Fonts/#Geist Mono", fonts["MonoFont"], StringComparison.Ordinal);
        Assert.Contains("Cascadia Mono", fonts["MonoFont"], StringComparison.Ordinal);
        Assert.EndsWith("Consolas", fonts["MonoFont"], StringComparison.Ordinal);
    }

    [Fact]
    public void AppManifest_DeclaresPerMonitorV2DpiAwareness()
    {
        XDocument manifest = XDocument.Load(Path.Combine(DesktopDirectory(), "app.manifest"));
        XNamespace asmV3 = "urn:schemas-microsoft-com:asm.v3";
        XNamespace windowsSettings2016 = "http://schemas.microsoft.com/SMI/2016/WindowsSettings";
        XNamespace windowsSettings2005 = "http://schemas.microsoft.com/SMI/2005/WindowsSettings";

        XElement windowsSettings = Assert.Single(manifest.Root!.Descendants(asmV3 + "windowsSettings"));
        XElement dpiAwareness = Assert.Single(windowsSettings.Elements(windowsSettings2016 + "dpiAwareness"));
        XElement dpiAware = Assert.Single(windowsSettings.Elements(windowsSettings2005 + "dpiAware"));

        Assert.Equal("PerMonitorV2", dpiAwareness.Value.Trim());
        Assert.Equal("true/pm", dpiAware.Value.Trim());
    }

    [Fact]
    public void StyleGuide_DocumentsDpiValidationAndFontFallback()
    {
        string guide = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "style-guide.md"));

        Assert.Contains("Segoe UI Variable", guide, StringComparison.Ordinal);
        Assert.Contains("Cascadia Mono", guide, StringComparison.Ordinal);
        Assert.Contains("PerMonitorV2", guide, StringComparison.Ordinal);
        Assert.Contains("100%", guide, StringComparison.Ordinal);
        Assert.Contains("125%", guide, StringComparison.Ordinal);
        Assert.Contains("150%", guide, StringComparison.Ordinal);
    }

    private static string DesktopDirectory()
    {
        string path = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
        return path;
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "DriverManager.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Raiz do repositório não encontrada.");
    }
}
