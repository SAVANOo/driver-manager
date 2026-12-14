using System.Windows;

namespace DriverManager.Desktop;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        LoadingText.Text = Strings.Get("SplashLoading");
        Loaded += (_, _) => SplashLoader.Start();
        Closed += (_, _) => SplashLoader.Stop();
    }
}
