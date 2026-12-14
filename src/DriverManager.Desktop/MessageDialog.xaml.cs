using System.Windows;
using System.Windows.Input;

namespace DriverManager.Desktop;

/// <summary>
/// Diálogo in-app temático (Rule UI-11): substitui o diálogo nativo do sistema,
/// recebe Owner, garante foco inicial no botão primário e fecha com Esc/Enter.
/// </summary>
public partial class MessageDialog : Window
{
    public bool Confirmed { get; private set; }

    public MessageDialog(string title, string message, string confirmText, string? cancelText = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(confirmText);

        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        AutomationPropertiesSetName(ConfirmButton, confirmText);

        if (string.IsNullOrEmpty(cancelText))
        {
            CancelButton.Visibility = Visibility.Collapsed;
            CancelButton.IsCancel = false;
        }
        else
        {
            CancelButton.Content = cancelText;
            AutomationPropertiesSetName(CancelButton, cancelText);
        }

        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    public static bool Show(Window? owner, string title, string message, string confirmText, string? cancelText = null)
    {
        var dialog = new MessageDialog(title, message, confirmText, cancelText);
        AttachOwner(dialog, owner);
        dialog.ShowDialog();
        return dialog.Confirmed;
    }

    public static void ShowError(Window? owner, string message) =>
        Show(owner, Strings.Get("DialogErrorTitle"), message, Strings.Get("DialogOk"));

    internal static void AttachOwner(MessageDialog dialog, Window? owner)
    {
        Window? resolved = owner ?? Application.Current?.MainWindow;
        if (resolved is not null && !ReferenceEquals(resolved, dialog) && resolved.IsLoaded)
        {
            dialog.Owner = resolved;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    private static void AutomationPropertiesSetName(UIElement element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Activate();
        ConfirmButton.Focus();
        Keyboard.Focus(ConfirmButton);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancel();
        }
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e) => Confirm();

    private void OnCancelClick(object sender, RoutedEventArgs e) => Cancel();

    internal void Confirm() => CloseWith(true);

    internal void Cancel() => CloseWith(false);

    private void CloseWith(bool confirmed)
    {
        Confirmed = confirmed;
        Close();
    }
}
