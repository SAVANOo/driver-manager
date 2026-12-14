namespace DriverManager.Core.Models;

/// <summary>
/// Classification of a detected update or missing component.
/// </summary>
public enum UpdateClassification
{
    /// <summary>
    /// Represents the outdated value.
    /// </summary>
    Outdated,
    /// <summary>
    /// Represents the missing value.
    /// </summary>
    Missing,
    /// <summary>
    /// Represents the faulty value.
    /// </summary>
    Faulty,
    /// <summary>
    /// Represents the game runtime value.
    /// </summary>
    GameRuntime
}
