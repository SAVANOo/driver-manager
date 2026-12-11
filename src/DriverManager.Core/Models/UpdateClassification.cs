namespace DriverManager.Core.Models;

/// <summary>
/// Classification of a detected update or missing component.
/// </summary>
public enum UpdateClassification
{
    Outdated,
    Missing,
    Faulty,
    GameRuntime
}
