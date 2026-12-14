using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DriverManager.Desktop;

namespace DriverManager.Tests.Desktop;

/// <summary>
/// Cobre o diálogo in-app temático (UI-11): sem MessageBox nativo, Owner
/// definido, foco inicial no botão primário e fluxos abrir/confirmar/cancelar/Esc.
/// </summary>
public sealed class MessageDialogTests
{
    [Fact]
    public void DesktopSource_DoesNotUseNativeMessageBox()
    {
        string desktopDir = Path.Combine(FindRepositoryRoot(), "src", "DriverManager.Desktop");
        string[] offenders = Directory
            .EnumerateFiles(desktopDir, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Where(path => !IsBuildOutput(path))
            .Where(path => File.ReadAllText(path).Contains("MessageBox", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Show_WithConfirm_SetsOwnerFocusesPrimaryAndReturnsConfirmed()
    {
        DialogStaHost.Run(() =>
        {
            var owner = new Window { Width = 320, Height = 200, Title = "Owner" };
            owner.Show();
            try
            {
                var dialog = new MessageDialog("Título", "Mensagem de teste", "Confirmar", "Cancelar");
                MessageDialog.AttachOwner(dialog, owner);
                bool ownerMatches = false;
                bool confirmFocused = false;
                bool cancelVisible = false;

                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                timer.Tick += (_, _) =>
                {
                    if (!dialog.IsLoaded)
                    {
                        return;
                    }

                    timer.Stop();
                    ownerMatches = ReferenceEquals(dialog.Owner, owner);
                    confirmFocused = ReferenceEquals(Keyboard.FocusedElement, dialog.ConfirmButton) ||
                                     ReferenceEquals(FocusManager.GetFocusedElement(dialog), dialog.ConfirmButton);
                    cancelVisible = dialog.CancelButton.Visibility == Visibility.Visible;
                    dialog.ConfirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                };
                timer.Start();

                dialog.ShowDialog();

                Assert.True(dialog.Confirmed);
                Assert.True(ownerMatches);
                Assert.True(confirmFocused);
                Assert.True(cancelVisible);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [Fact]
    public void Show_WhenCancelClicked_ReturnsNotConfirmed()
    {
        DialogStaHost.Run(() =>
        {
            var owner = new Window { Width = 320, Height = 200, Title = "Owner" };
            owner.Show();
            try
            {
                var dialog = new MessageDialog("Confirmar ação", "Deseja continuar?", "Confirmar", "Cancelar");
                MessageDialog.AttachOwner(dialog, owner);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                timer.Tick += (_, _) =>
                {
                    if (!dialog.IsLoaded)
                    {
                        return;
                    }

                    timer.Stop();
                    dialog.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                };
                timer.Start();

                dialog.ShowDialog();

                Assert.False(dialog.Confirmed);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    [Fact]
    public void Show_WhenEscapePressed_ClosesAsCancelled()
    {
        DialogStaHost.Run(() =>
        {
            var owner = new Window { Width = 320, Height = 200, Title = "Owner" };
            owner.Show();
            try
            {
                var dialog = new MessageDialog("Confirmar ação", "Deseja continuar?", "Confirmar", "Cancelar");
                MessageDialog.AttachOwner(dialog, owner);
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                timer.Tick += (_, _) =>
                {
                    if (!dialog.IsLoaded)
                    {
                        return;
                    }

                    timer.Stop();
                    PresentationSource source = PresentationSource.FromVisual(dialog)
                        ?? throw new InvalidOperationException("Diálogo sem PresentationSource.");
                    var keyEvent = new KeyEventArgs(
                        Keyboard.PrimaryDevice,
                        source,
                        Environment.TickCount,
                        Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent
                    };
                    dialog.RaiseEvent(keyEvent);
                };
                timer.Start();

                dialog.ShowDialog();

                Assert.False(dialog.Confirmed);
            }
            finally
            {
                owner.Close();
            }
        });
    }

    private static bool IsBuildOutput(string path) =>
        path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
        path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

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

/// <summary>
/// Hospeda um único Dispatcher em thread STA para os testes WPF reais.
/// </summary>
internal static class DialogStaHost
{
    private static readonly Lazy<Dispatcher> HostDispatcher = new(Start, LazyThreadSafetyMode.ExecutionAndPublication);

    public static void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        HostDispatcher.Value.Invoke(action);
    }

    private static Dispatcher Start()
    {
        using var ready = new ManualResetEventSlim();
        Dispatcher? dispatcher = null;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                ready.Set();
            }

            if (failure is null)
            {
                Dispatcher.Run();
            }
        })
        {
            IsBackground = true,
            Name = "MessageDialogTests.STA"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();

        if (failure is not null)
        {
            throw new InvalidOperationException("Falha ao iniciar host STA dos testes de diálogo.", failure);
        }

        return dispatcher!;
    }
}
