using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>A miniature monitor with the dock drawn on its edge, so placement changes are visible at a glance.</summary>
internal sealed class PlacementPreview : Control
{
    private static readonly IBrush ScreenBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#2B5BA8"), 0), new GradientStop(Color.Parse("#7A3FA0"), 1) },
    };

    private static readonly IPen FramePen = new Pen(new SolidColorBrush(Color.Parse("#8A8A8A")), 3);
    private static readonly IBrush BarBrush = new SolidColorBrush(Color.FromArgb(0xE6, 0xF3, 0xF3, 0xF3));
    private static readonly IBrush DotBrush = new SolidColorBrush(Color.Parse("#4DA3FF"));

    private Edge _edge = Edge.Bottom;
    private double _percent = 50;
    private double _aspect = 16.0 / 9;
    private int _items = 4;

    public PlacementPreview()
    {
        Width = 220;
        Height = 130;
        HorizontalAlignment = HorizontalAlignment.Center;
    }

    public void Update(Edge edge, double percent, double aspect, int items)
    {
        _edge = edge;
        _percent = Math.Clamp(percent, 0, 100);
        _aspect = aspect > 0 ? aspect : 16.0 / 9;
        _items = Math.Clamp(items, 1, 6);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size).Deflate(6);
        var w = area.Width;
        var h = w / _aspect;
        if (h > area.Height)
        {
            h = area.Height;
            w = h * _aspect;
        }

        var screen = new Rect(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        context.DrawRectangle(ScreenBrush, FramePen, screen, 4, 4);

        var horizontal = _edge is Edge.Top or Edge.Bottom;
        var thickness = Math.Max(8, Math.Min(w, h) * 0.13);
        const double inset = 4;
        // The clamp ranges below need room for the inset on both ends, otherwise min > max and Math.Clamp throws.
        var length = Math.Max(0, Math.Min((horizontal ? w : h) - 2 * inset, _items * thickness * 1.25 + thickness));
        var t = _percent / 100;

        Rect bar;
        if (horizontal)
        {
            var x = Math.Clamp(screen.X + t * screen.Width - length / 2, screen.X + inset, screen.Right - inset - length);
            var y = _edge == Edge.Top ? screen.Y + inset : screen.Bottom - inset - thickness;
            bar = new Rect(x, y, length, thickness);
        }
        else
        {
            var y = Math.Clamp(screen.Y + t * screen.Height - length / 2, screen.Y + inset, screen.Bottom - inset - length);
            var x = _edge == Edge.Left ? screen.X + inset : screen.Right - inset - thickness;
            bar = new Rect(x, y, thickness, length);
        }

        context.DrawRectangle(BarBrush, null, bar, thickness / 2.5, thickness / 2.5);

        var dot = thickness * 0.5;
        var step = (horizontal ? bar.Width : bar.Height) / (_items + 0.0);
        for (var i = 0; i < _items; i++)
        {
            var c = (horizontal ? bar.X : bar.Y) + step * (i + 0.5);
            var rect = horizontal
                ? new Rect(c - dot / 2, bar.Y + (thickness - dot) / 2, dot, dot)
                : new Rect(bar.X + (thickness - dot) / 2, c - dot / 2, dot, dot);
            context.DrawRectangle(DotBrush, null, rect, dot / 4, dot / 4);
        }
    }
}
