using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using NeoDock.Core;

namespace NeoDock.App;

/// <summary>
/// A click-through arrow floating next to a dock, so the dock a settings page refers to can be found.
/// A separate window keeps the dock's own size and screen reservation untouched.
/// </summary>
internal sealed class DockMarker : Window
{
    private const double Size = 48, Gap = 6, Bob = 8;

    private readonly RotateTransform _rotate = new();
    private PixelPoint _anchor;
    private double _dirX, _dirY;
    private bool _animating;
    private TimeSpan _start;

    public DockMarker()
    {
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        CanResize = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Width = Size;
        Height = Size;

        // Points down by default; rotated per edge.
        Content = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M 14,4 L 34,4 L 34,22 L 44,22 L 24,44 L 4,22 L 14,22 Z"),
            Fill = new SolidColorBrush(Color.Parse("#4DA3FF")),
            Stroke = Brushes.White,
            StrokeThickness = 2.5,
            StrokeJoin = PenLineJoin.Round,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = _rotate,
        };

        Opened += (_, _) =>
        {
            if (TryGetPlatformHandle()?.Handle is { } h && h != 0)
                NeoDock.Platform.Windows.NativeWindow.MakeOverlayWindow(h);
            Place(0);
        };
    }

    /// <summary>Puts the arrow beside <paramref name="bar"/> (screen pixels), on the side away from <paramref name="edge"/>, pointing at it.</summary>
    public void Point(PixelRect bar, Edge edge, double scale)
    {
        var size = (int)Math.Round(Size * scale);
        var gap = (int)Math.Round(Gap * scale);
        (_dirX, _dirY, _rotate.Angle) = edge switch
        {
            Edge.Bottom => (0.0, 1.0, 0.0),
            Edge.Top => (0.0, -1.0, 180.0),
            Edge.Left => (-1.0, 0.0, 90.0),
            _ => (1.0, 0.0, -90.0),
        };

        _anchor = edge switch
        {
            Edge.Bottom => new PixelPoint(bar.Center.X - size / 2, bar.Y - size - gap),
            Edge.Top => new PixelPoint(bar.Center.X - size / 2, bar.Bottom + gap),
            Edge.Left => new PixelPoint(bar.Right + gap, bar.Center.Y - size / 2),
            _ => new PixelPoint(bar.X - size - gap, bar.Center.Y - size / 2),
        };
        _scale = scale;
        Place(0);
    }

    private double _scale = 1;

    private void Place(double offset)
    {
        if (TryGetPlatformHandle()?.Handle is not { } h || h == 0) return;
        var d = offset * _scale;
        NeoDock.Platform.Windows.NativeWindow.Move(h, _anchor.X + (int)Math.Round(_dirX * d), _anchor.Y + (int)Math.Round(_dirY * d));
    }

    public void ShowMarker()
    {
        if (!IsVisible) Show();
        if (TryGetPlatformHandle()?.Handle is { } h && h != 0) NeoDock.Platform.Windows.NativeWindow.Raise(h);
        if (_animating) return;
        _animating = true;
        _start = TimeSpan.Zero;
        RequestAnimationFrame(OnFrame);
    }

    public void HideMarker()
    {
        _animating = false;
        Hide();
    }

    // Bobs toward the dock and back; time-based so the motion stays smooth under uneven frame pacing.
    private void OnFrame(TimeSpan now)
    {
        if (!_animating) return;
        if (_start == TimeSpan.Zero) _start = now;
        var t = (now - _start).TotalSeconds;
        Place(Bob * (0.5 + 0.5 * Math.Sin(t * Math.PI * 2.4)));
        RequestAnimationFrame(OnFrame);
    }
}
