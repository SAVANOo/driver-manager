using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DriverManager.Desktop.Themes;

/// <summary>
/// Assinatura animada do ícone Silicon Core: desenho por <c>stroke-dashoffset</c>
/// em ciclo único de 1.1s. Respeita <see cref="SystemParameters.ClientAreaAnimation"/>.
/// </summary>
public partial class SiliconCoreMark : UserControl
{
    public static readonly TimeSpan LoopDuration = TimeSpan.FromSeconds(1.1);

    private Storyboard? _storyboard;
    private bool _isAnimating;

    public SiliconCoreMark()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Duração de um ciclo de desenho (limite aprovado: 1.2s).</summary>
    public static TimeSpan AnimationDuration => LoopDuration;

    /// <summary>Respeita a configuração de animações do Windows.</summary>
    public static bool IsAnimationEnabled => SystemParameters.ClientAreaAnimation;

    public void Start()
    {
        _isAnimating = true;
        ApplyState();
    }

    public void Stop()
    {
        _isAnimating = false;
        StopStoryboard();
        SetDashOffset(0);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        if (_isAnimating)
        {
            ApplyState();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
        StopStoryboard();
    }

    private void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation) && _isAnimating)
        {
            ApplyState();
        }
    }

    private void ApplyState()
    {
        StopStoryboard();

        if (!IsAnimationEnabled)
        {
            SetDashOffset(0);
            return;
        }

        var storyboard = new Storyboard();
        AddTrace(storyboard, OuterDiePath);
        AddTrace(storyboard, CorePath);
        AddTrace(storyboard, PinsPath);

        _storyboard = storyboard;
        storyboard.Begin(this, true);
    }

    private static void AddTrace(Storyboard storyboard, Path path)
    {
        double dashLength = Math.Max(1.0, MeasureLength(path.Data) / path.StrokeThickness);
        path.StrokeDashArray = new DoubleCollection { dashLength, dashLength };
        path.StrokeDashOffset = dashLength;

        var animation = new DoubleAnimation(dashLength, 0, LoopDuration)
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(animation, path);
        Storyboard.SetTargetProperty(animation, new PropertyPath(Shape.StrokeDashOffsetProperty));
        storyboard.Children.Add(animation);
    }

    private void StopStoryboard()
    {
        _storyboard?.Stop(this);
        _storyboard = null;
    }

    private void SetDashOffset(double offset)
    {
        OuterDiePath.StrokeDashOffset = offset;
        CorePath.StrokeDashOffset = offset;
        PinsPath.StrokeDashOffset = offset;
    }

    private static double MeasureLength(Geometry geometry)
    {
        PathGeometry flattened = geometry.GetFlattenedPathGeometry(0.1, ToleranceType.Absolute);
        double total = 0;

        foreach (PathFigure figure in flattened.Figures)
        {
            Point current = figure.StartPoint;
            foreach (PathSegment segment in figure.Segments)
            {
                if (segment is PolyLineSegment polyLine)
                {
                    foreach (Point point in polyLine.Points)
                    {
                        total += (point - current).Length;
                        current = point;
                    }
                }
                else if (segment is LineSegment line)
                {
                    total += (line.Point - current).Length;
                    current = line.Point;
                }
            }
        }

        return total;
    }
}
