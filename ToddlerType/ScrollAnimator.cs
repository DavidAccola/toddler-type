using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ToddlerType;

/// <summary>
/// Smooth scroll animation using CompositionTarget.Rendering — a per-frame
/// callback that runs in sync with WPF's render loop.
///
/// Why not Storyboard:
///   Storyboard animations hold the animated property at their final value
///   (FillBehavior=HoldEnd by default). Stopping and restarting on every keypress
///   causes the property to snap back momentarily before the new animation begins,
///   producing visible stutter. Per-frame lerp avoids this entirely — we always
///   read the true current offset and smoothly move toward the target.
/// </summary>
public class ScrollAnimator
{
    private readonly ScrollViewer _scrollViewer;

    // The offset we are animating toward
    private double _targetOffset;

    // Whether we are currently animating
    private bool _isAnimating;

    // Move at most this many pixels per frame (~60fps = ~300ms for one 84px line)
    private const double PixelsPerFrame = 5.0;
    private const double StopThreshold = 0.5;

    public ScrollAnimator(ScrollViewer scrollViewer)
    {
        _scrollViewer = scrollViewer;
        _targetOffset = scrollViewer.VerticalOffset;
    }

    public void ScrollTo(double targetOffset)
    {
        _targetOffset = Math.Max(0, targetOffset);

        if (!_isAnimating)
        {
            _isAnimating = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double current = _scrollViewer.VerticalOffset;
        double delta = _targetOffset - current;

        if (Math.Abs(delta) < StopThreshold)
        {
            _scrollViewer.ScrollToVerticalOffset(_targetOffset);
            StopAnimation();
            return;
        }

        // Move a fixed number of pixels per frame toward target
        // This ensures even small distances (one line) take a visible amount of time
        double step = Math.Min(Math.Abs(delta), PixelsPerFrame) * Math.Sign(delta);
        _scrollViewer.ScrollToVerticalOffset(current + step);
    }

    private void StopAnimation()
    {
        CompositionTarget.Rendering -= OnRendering;
        _isAnimating = false;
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
