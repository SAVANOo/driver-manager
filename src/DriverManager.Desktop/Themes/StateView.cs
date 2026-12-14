using System.Windows;
using System.Windows.Controls;
using DriverManager.Core.Presentation;

namespace DriverManager.Desktop.Themes;

/// <summary>
/// Controle reutilizável para estados vazio, erro e loading (UI-14).
/// Renderiza o <see cref="StateViewState"/> atual e usa o <see cref="ContentControl.Content"/>
/// como conteúdo de carregamento específico da tela (ex.: <see cref="SkeletonList"/>).
/// </summary>
public sealed class StateView : ContentControl
{
    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State),
        typeof(StateViewState),
        typeof(StateView),
        new PropertyMetadata(StateViewState.Hidden, OnStateChanged));

    public StateView()
    {
        Focusable = false;
        Visibility = Visibility.Collapsed;
    }

    public StateViewState State
    {
        get => (StateViewState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (StateView)d;
        StateViewState state = e.NewValue as StateViewState ?? StateViewState.Hidden;
        view.Visibility = state.IsVisible ? Visibility.Visible : Visibility.Collapsed;
    }
}
