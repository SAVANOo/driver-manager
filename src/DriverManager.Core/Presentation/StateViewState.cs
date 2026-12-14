namespace DriverManager.Core.Presentation;

/// <summary>Estados visuais compartilhados pelo controle reutilizável StateView.</summary>
public enum StateViewKind
{
    None,
    Loading,
    Empty,
    Error
}

/// <summary>
/// Estado de apresentação para telas com os três estados padronizados
/// (loading, vazio e erro). Independente de WPF para ser testado no ViewModel.
/// </summary>
public sealed record StateViewState(bool IsVisible, StateViewKind Kind, string Title, string Description)
{
    public static StateViewState Hidden { get; } = new(false, StateViewKind.None, string.Empty, string.Empty);

    public bool IsLoading => IsVisible && Kind == StateViewKind.Loading;

    public bool IsEmpty => IsVisible && Kind == StateViewKind.Empty;

    public bool IsError => IsVisible && Kind == StateViewKind.Error;

    public bool IsMessageVisible => IsVisible && Kind is StateViewKind.Empty or StateViewKind.Error;

    public static StateViewState Loading(string title, string description) =>
        new(true, StateViewKind.Loading, title, description);

    public static StateViewState Empty(string title, string description) =>
        new(true, StateViewKind.Empty, title, description);

    public static StateViewState Error(string title, string description) =>
        new(true, StateViewKind.Error, title, description);
}
