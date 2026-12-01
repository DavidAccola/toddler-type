using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ToddlerType;

/// <summary>
/// Provides smooth animated scrolling for a ScrollViewer using an attached
/// dependency property (since ScrollViewer.VerticalOffset is read-only and
/// cannot be animated directly).
/// Based on: https://stackoverflow.com/questions/7153302/scroll-animation
/// </summary>
public static class ScrollAnimator
{
    // Attached dependency property that calls ScrollToVerticalOffset on change.
    // Because it's a real DependencyProperty, WPF's Storyboard can animate it.
    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.RegisterAttached(
            "VerticalOffset",
            typeof(double),
            typeof(ScrollAnimator),
            new UIPropertyMetadata(0.0, OnVerticalOffsetChanged));

    public static void SetVerticalOffset(FrameworkElement target, double value)
        => target.SetValue(VerticalOffsetProperty, value);

    public static double GetVerticalOffset(FrameworkElement target)
        => (double)target.GetValue(VerticalOffsetProperty);

    private static void OnVerticalOffsetChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is ScrollViewer sv)
            sv.ScrollToVerticalOffset((double)e.NewValue);
    }

    /// <summary>
    /// Animates the ScrollViewer to the target vertical offset.
    /// </summary>
    public static void AnimateTo(ScrollViewer scrollViewer, double toOffset, double durationMs = 250)
    {
        var animation = new DoubleAnimation
        {
            From = scrollViewer.VerticalOffset,
            To = toOffset,
            DecelerationRatio = 0.4,
            Duration = new Duration(TimeSpan.FromMilliseconds(durationMs))
        };

        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        Storyboard.SetTarget(animation, scrollViewer);
        Storyboard.SetTargetProperty(animation, new PropertyPath(VerticalOffsetProperty));
        storyboard.Begin();
    }

    /// <summary>
    /// Walks the visual tree to find the first child of type T.
    /// Used to retrieve the internal ScrollViewer from a RichTextBox.
    /// </summary>
    public static T? FindVisualChild<T>(DependencyObject parent) where T : Visual
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;

            var descendant = FindVisualChild<T>(child);
            if (descendant != null)
                return descendant;
        }
        return null;
    }
}
