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

/// <summary>
/// Estado de apresentação para telas com os três estados padronizados
/// (loading, vazio e erro). Independente de WPF para ser testado no ViewModel.
/// </summary>
/// <param name="IsVisible">The is visible value.</param>
/// <param name="Kind">The kind value.</param>
/// <param name="Title">The title value.</param>
/// <param name="Description">The description value.</param>
public sealed record StateViewState(bool IsVisible, StateViewKind Kind, string Title, string Description)
{
    /// <summary>
    /// Gets or sets the hidden.
    /// </summary>
    public static StateViewState Hidden { get; } = new(false, StateViewKind.None, string.Empty, string.Empty);

    /// <summary>
    /// Gets or sets the is loading.
    /// </summary>
    public bool IsLoading => IsVisible && Kind == StateViewKind.Loading;

    /// <summary>
    /// Gets or sets the is empty.
    /// </summary>
    public bool IsEmpty => IsVisible && Kind == StateViewKind.Empty;

    /// <summary>
    /// Gets or sets the is error.
    /// </summary>
    public bool IsError => IsVisible && Kind == StateViewKind.Error;

    /// <summary>
    /// Gets or sets the is message visible.
    /// </summary>
    public bool IsMessageVisible => IsVisible && Kind is StateViewKind.Empty or StateViewKind.Error;

    /// <summary>
    /// Executes the loading operation.
    /// </summary>
    public static StateViewState Loading(string title, string description) =>
        new(true, StateViewKind.Loading, title, description);

    /// <summary>
    /// Executes the empty operation.
    /// </summary>
    public static StateViewState Empty(string title, string description) =>
        new(true, StateViewKind.Empty, title, description);

    /// <summary>
    /// Executes the error operation.
    /// </summary>
    public static StateViewState Error(string title, string description) =>
        new(true, StateViewKind.Error, title, description);
}
