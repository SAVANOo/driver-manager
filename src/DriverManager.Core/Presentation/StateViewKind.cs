namespace DriverManager.Core.Presentation;

/// <summary>Estados visuais compartilhados pelo controle reutilizável StateView.</summary>
public enum StateViewKind
{
    /// <summary>
    /// Represents the none value.
    /// </summary>
    None,
    /// <summary>
    /// Represents the loading value.
    /// </summary>
    Loading,
    /// <summary>
    /// Represents the empty value.
    /// </summary>
    Empty,
    /// <summary>
    /// Represents the error value.
    /// </summary>
    Error
}
