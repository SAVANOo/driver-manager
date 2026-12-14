using DriverManager.Core.Presentation;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Garante o controle reutilizável StateView (UI-14): mesmo controle para
/// loading/vazio/erro nas telas Scanner, Inventário e Histórico.
/// </summary>
public sealed class StateViewTests
{
    [Fact]
    public void StateViewState_ComputesVisibilityFlagsForEachKind()
    {
        StateViewState hidden = StateViewState.Hidden;
        StateViewState loading = StateViewState.Loading("Carregando", "Aguarde");
        StateViewState empty = StateViewState.Empty("Vazio", "Nada aqui");
        StateViewState error = StateViewState.Error("Erro", "Falhou");

        Assert.False(hidden.IsVisible);
        Assert.False(hidden.IsLoading);
        Assert.False(hidden.IsMessageVisible);

        Assert.True(loading.IsVisible);
        Assert.True(loading.IsLoading);
        Assert.False(loading.IsMessageVisible);

        Assert.True(empty.IsEmpty);
        Assert.True(empty.IsMessageVisible);
        Assert.False(empty.IsError);

        Assert.True(error.IsError);
        Assert.True(error.IsMessageVisible);
        Assert.False(error.IsEmpty);
    }

    [Fact]
    public void MainWindow_UsesSameStateViewControlInScannerInventoryAndHistory()
    {
        string xaml = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "MainWindow.xaml"));

        Assert.Contains("<themes:StateView State=\"{Binding ScanState}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:StateView State=\"{Binding InventoryState}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("<themes:StateView State=\"{Binding HistoryState}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ScanEmptyStateBorder", xaml, StringComparison.Ordinal);
        Assert.Equal(3, CountOccurrences(xaml, "<themes:StateView "));
    }

    [Fact]
    public void StateViewControl_RendersLoadingEmptyAndErrorStates()
    {
        string xaml = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "Themes", "Controls.xaml"));
        string code = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop", "Themes", "StateView.cs"));

        Assert.Contains("TargetType=\"{x:Type themes:StateView}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("State.IsLoading", xaml, StringComparison.Ordinal);
        Assert.Contains("State.IsMessageVisible", xaml, StringComparison.Ordinal);
        Assert.Contains("State.IsError", xaml, StringComparison.Ordinal);
        Assert.Contains("public sealed class StateView : ContentControl", code, StringComparison.Ordinal);
        Assert.Contains("DependencyProperty.Register", code, StringComparison.Ordinal);
        Assert.Contains("nameof(State)", code, StringComparison.Ordinal);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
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
