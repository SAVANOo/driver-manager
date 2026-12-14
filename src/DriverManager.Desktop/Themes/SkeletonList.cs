using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DriverManager.Desktop.Themes;

/// <summary>
/// Skeleton loader reutilizável (Rule 5.7): ocupa exatamente a mesma altura das linhas
/// reais para evitar salto de layout e pulsa suavemente respeitando
/// <see cref="SystemParameters.ClientAreaAnimation"/>.
/// </summary>
public sealed class SkeletonList : StackPanel
{
    public static readonly DependencyProperty RowCountProperty = DependencyProperty.Register(
        nameof(RowCount),
        typeof(int),
        typeof(SkeletonList),
        new FrameworkPropertyMetadata(4, OnLayoutPropertyChanged));

    public static readonly DependencyProperty RowHeightProperty = DependencyProperty.Register(
        nameof(RowHeight),
        typeof(double),
        typeof(SkeletonList),
        new FrameworkPropertyMetadata(64.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty RowGapProperty = DependencyProperty.Register(
        nameof(RowGap),
        typeof(double),
        typeof(SkeletonList),
        new FrameworkPropertyMetadata(8.0, OnLayoutPropertyChanged));

    public static readonly DependencyProperty IsCardProperty = DependencyProperty.Register(
        nameof(IsCard),
        typeof(bool),
        typeof(SkeletonList),
        new FrameworkPropertyMetadata(true, OnLayoutPropertyChanged));

    public static readonly DependencyProperty BadgeWidthProperty = DependencyProperty.Register(
        nameof(BadgeWidth),
        typeof(double),
        typeof(SkeletonList),
        new FrameworkPropertyMetadata(72.0, OnLayoutPropertyChanged));

    private static readonly double[] PrimaryWidths = [210, 160, 190, 145, 205, 170];
    private static readonly double[] SecondaryWidths = [138, 108, 152, 92, 126, 112];

    private bool _isLoaded;
    private bool _isPulsing;

    public SkeletonList()
    {
        Orientation = Orientation.Vertical;
        Focusable = false;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        RebuildRows();
    }

    public int RowCount
    {
        get => (int)GetValue(RowCountProperty);
        set => SetValue(RowCountProperty, value);
    }

    public double RowHeight
    {
        get => (double)GetValue(RowHeightProperty);
        set => SetValue(RowHeightProperty, value);
    }

    public double RowGap
    {
        get => (double)GetValue(RowGapProperty);
        set => SetValue(RowGapProperty, value);
    }

    public bool IsCard
    {
        get => (bool)GetValue(IsCardProperty);
        set => SetValue(IsCardProperty, value);
    }

    public double BadgeWidth
    {
        get => (double)GetValue(BadgeWidthProperty);
        set => SetValue(BadgeWidthProperty, value);
    }

    /// <summary>Duração de um ciclo de pulso do skeleton.</summary>
    public static TimeSpan PulseDuration => TimeSpan.FromSeconds(0.9);

    /// <summary>Respeita a configuração de animações do Windows.</summary>
    public static bool IsAnimationEnabled => SystemParameters.ClientAreaAnimation;

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((SkeletonList)d).RebuildRows();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        UpdatePulse();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
        StopPulse();
    }

    private void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation))
        {
            UpdatePulse();
        }
    }

    private void UpdatePulse()
    {
        if (!_isLoaded || !IsAnimationEnabled)
        {
            StopPulse();
            return;
        }

        if (_isPulsing)
        {
            return;
        }

        var animation = new DoubleAnimation(1.0, 0.55, PulseDuration)
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        BeginAnimation(OpacityProperty, animation);
        _isPulsing = true;
    }

    private void StopPulse()
    {
        BeginAnimation(OpacityProperty, null);
        Opacity = 1.0;
        _isPulsing = false;
    }

    private void RebuildRows()
    {
        Children.Clear();

        for (int index = 0; index < Math.Max(0, RowCount); index++)
        {
            Children.Add(BuildRow(index));
        }
    }

    private Border BuildRow(int index)
    {
        bool card = IsCard;
        var row = new Border
        {
            Height = RowHeight,
            Margin = new Thickness(0, 0, 0, RowGap),
            CornerRadius = card ? ResolveRadius("RadiusCard") : default,
            BorderThickness = card ? new Thickness(1) : new Thickness(0),
            Padding = card ? new Thickness(14, 11, 14, 11) : new Thickness(8, 5, 8, 5),
            SnapsToDevicePixels = true
        };

        if (card)
        {
            row.SetResourceReference(Border.BackgroundProperty, "Surface2Brush");
            row.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        }
        else
        {
            row.Background = Brushes.Transparent;
        }

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textColumn = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textColumn.Children.Add(BuildBar(PrimaryWidths[index % PrimaryWidths.Length], 10));
        Border secondary = BuildBar(SecondaryWidths[index % SecondaryWidths.Length], 8);
        secondary.Margin = new Thickness(0, 8, 0, 0);
        textColumn.Children.Add(secondary);
        grid.Children.Add(textColumn);

        var badge = BuildBar(BadgeWidth, 20);
        badge.CornerRadius = ResolveRadius("RadiusBadge");
        badge.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(badge, 1);
        grid.Children.Add(badge);

        row.Child = grid;
        return row;
    }

    private static Border BuildBar(double width, double height)
    {
        var bar = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = ResolveRadius("RadiusBadge"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        bar.SetResourceReference(Border.BackgroundProperty, "Surface3Brush");
        return bar;
    }

    private static CornerRadius ResolveRadius(string tokenKey) =>
        Application.Current?.TryFindResource(tokenKey) is CornerRadius radius ? radius : default;
}
