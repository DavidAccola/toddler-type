using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ToddlerType;

/// <summary>
/// Smooth scroll animation using CompositionTarget.Rendering — a per-frame
/// callback that runs in sync with WPF's render loop.
///
/// Why not Storyboard:
///   Storyboard animations hold the animated property at their final value
///   (FillBehavior=HoldEnd by default). Stopping and restarting on every keypress
///   causes the property to snap back momentarily before the new animation begins,
///   producing visible stutter. Per-frame fixed-step movement avoids this — we
///   always read the true current offset and move a fixed number of pixels toward
///   the target each frame.
///
/// Why external ScrollViewer with CanContentScroll=False:
///   RichTextBox's internal ScrollViewer only scrolls by whole line heights, so
///   sub-line pixel offsets snap immediately. The external ScrollViewer supports
///   true pixel-level scrolling, making the animation visibly gradual.
/// </summary>
public class ScrollAnimator
{
    private readonly ScrollViewer _scrollViewer;

    private double _targetOffset;
    private bool _isAnimating;

    // Pixels moved per frame at ~60fps. 5px/frame ≈ 300ms for one 84px line.
    private const double PixelsPerFrame = 5.0;
    private const double StopThreshold = 0.5;

    public ScrollAnimator(ScrollViewer scrollViewer)
    {
        _scrollViewer = scrollViewer;
        _targetOffset = scrollViewer.VerticalOffset;
    }

    /// <summary>
    /// Set a new scroll target. If already animating, just updates the target —
    /// the render loop picks it up next frame with no restart or stutter.
    /// </summary>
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
