using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AudioFool.Theming;

/// <summary>
/// Lays its child out narrower than the room it is given, by <see cref="Scale"/>,
/// so a lyric line drawn that much larger still fits: no line rewraps when it is
/// lit (the Lyrics window; the phone's rule).
/// </summary>
public sealed class GrowRoom : Decorator
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(GrowRoom),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Scale
    {
        get => (double)GetValue(ScaleProperty);
        set => SetValue(ScaleProperty, value);
    }

    private double Room(double width) => double.IsInfinity(width) || Scale <= 0 ? width : width / Scale;

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is null)
            return default;
        Child.Measure(new Size(Room(constraint.Width), constraint.Height));
        return Child.DesiredSize;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        // The child was measured in the narrower room already: its desired width
        // fits it, and dividing again here would cut its text off.
        Child?.Arrange(new Rect(0, 0, Math.Min(arrangeSize.Width, Child.DesiredSize.Width), arrangeSize.Height));
        return arrangeSize;
    }
}

/// <summary>
/// <c>theme:LyricGrow.IsCurrent</c> on a lyric line: true grows it to
/// <c>lyrics.currentScale</c> from its left edge, false shrinks it back, each over
/// <c>lyrics.changeMs</c>. The line needs a <see cref="ScaleTransform"/> as its
/// <c>RenderTransform</c>; one is set when it has none.
/// </summary>
public static class LyricGrow
{
    public static readonly DependencyProperty IsCurrentProperty = DependencyProperty.RegisterAttached(
        "IsCurrent", typeof(bool), typeof(LyricGrow), new PropertyMetadata(false, OnChanged));

    public static bool GetIsCurrent(DependencyObject d) => (bool)d.GetValue(IsCurrentProperty);
    public static void SetIsCurrent(DependencyObject d, bool value) => d.SetValue(IsCurrentProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;

        if (element.RenderTransform is not ScaleTransform scale || scale.IsFrozen)
        {
            scale = new ScaleTransform();
            element.RenderTransform = scale;
            element.RenderTransformOrigin = new Point(0, 0.5);
        }

        var app = Application.Current;
        var to = (bool)e.NewValue && app.TryFindResource("lyrics.currentScale") is double s ? s : 1.0;
        var ms = app.TryFindResource("lyrics.changeMs") is double m ? m : 0;
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }
}
