
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DriverManager.Desktop.Themes;

/// <summary>
/// Animação de varredura do scanner (view pura, sem regra de negócio).
/// </summary>
internal sealed class ScanRadarAnimation(RotateTransform radarRotate, ProgressBar progressBar)
{
    private Storyboard? _storyboard;

    public void Start()
    {
        var spin = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.0)) { RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(spin, radarRotate);
        Storyboard.SetTargetProperty(spin, new PropertyPath(RotateTransform.AngleProperty));

        var pulse = new DoubleAnimation(1.0, 0.55, TimeSpan.FromSeconds(0.65))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(pulse, progressBar);
        Storyboard.SetTargetProperty(pulse, new PropertyPath(UIElement.OpacityProperty));

        _storyboard = new Storyboard();
        _storyboard.Children.Add(spin);
        _storyboard.Children.Add(pulse);
        _storyboard.Begin();
    }

    public void Stop()
    {
        _storyboard?.Stop();
        _storyboard = null;
        progressBar.Opacity = 1.0;
    }
}
