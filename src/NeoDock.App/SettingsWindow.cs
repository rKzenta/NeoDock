using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using NeoDock.App.Settings;
using NeoDock.Core;

namespace NeoDock.App;

/// <summary>
/// The single settings window. Pages form a navigation stack shown as breadcrumbs
/// (Docks › Dock › Items › Item); clicking a crumb pops back to that page.
/// </summary>
public sealed class SettingsWindow : Window
{
    /// <summary>One level of the navigation stack. <paramref name="Valid"/> turns false once the model object is gone.</summary>
    internal sealed record Page(Func<string> Title, Func<Control> Build, Func<bool> Valid, DockConfig? Dock = null);

    private static readonly IBrush LinkBrush = new SolidColorBrush(Color.Parse("#4DA3FF"));

    private readonly List<Page> _stack = [];
    private readonly StackPanel _crumbs = new() { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(16, 12, 16, 4) };
    private readonly ScrollViewer _body = new() { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };

    internal DockManager Manager { get; }

    public SettingsWindow(DockManager manager)
    {
        Manager = manager;
        Title = "NeoDock settings";
        Width = 660;
        var screen = Screens.Primary;
        Height = screen == null ? 760 : Math.Min(760, screen.WorkingArea.Height / screen.Scaling - 40);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var root = new DockPanel();
        DockPanel.SetDock(_crumbs, Dock.Top);
        root.Children.Add(_crumbs);

        var footer = new TextBlock
        {
            Text = $"NeoDock {typeof(App).Assembly.GetName().Version!.ToString(3)}",
            Opacity = 0.6,
            FontSize = 12,
            Margin = new Thickness(16, 4, 16, 8),
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(_body);
        Content = root;

        Push(DocksPage.Create(this));
    }

    internal void Push(Page page)
    {
        _stack.Add(page);
        Render();
    }

    private void Render()
    {
        RebuildCrumbs();
        Manager.MarkDock(_stack[^1].Dock);
        _body.Content = new Border { Padding = new Thickness(16, 6, 16, 16), Child = _stack[^1].Build() };
    }

    /// <summary>Pops pages until the one at <paramref name="depth"/> is on top.</summary>
    internal void PopTo(int depth)
    {
        if (depth < 0 || depth >= _stack.Count) return;
        _stack.RemoveRange(depth + 1, _stack.Count - depth - 1);
        Render();
    }

    internal void Pop() => PopTo(_stack.Count - 2);

    /// <summary>Re-reads the model after a change made outside the window (dock menu, drag, drop).</summary>
    internal void Refresh()
    {
        var firstGone = _stack.FindIndex(p => !p.Valid());
        if (firstGone > 0) _stack.RemoveRange(firstGone, _stack.Count - firstGone);
        Render();
    }

    /// <summary>Only the breadcrumb text (e.g. after renaming a dock); the page itself keeps its focus.</summary>
    internal void RefreshCrumbs() => RebuildCrumbs();

    /// <summary>Navigates to a dock page, or to an item page when <paramref name="item"/> is given.</summary>
    internal void GoTo(DockConfig? dock, DockItem? item = null, bool itemsOnly = false)
    {
        _stack.RemoveRange(1, _stack.Count - 1);
        if (dock != null)
        {
            _stack.Add(DockPage.Create(this, dock));
            if (item != null || itemsOnly) _stack.Add(ItemsPage.Create(this, dock));
            if (item != null) _stack.Add(ItemPage.Create(this, dock, item));
        }

        Render();
    }

    private void RebuildCrumbs()
    {
        _crumbs.Children.Clear();
        for (var i = 0; i < _stack.Count; i++)
        {
            if (i > 0) _crumbs.Children.Add(new TextBlock { Text = "›", VerticalAlignment = VerticalAlignment.Center, Opacity = 0.6 });
            var title = _stack[i].Title();
            if (i == _stack.Count - 1)
            {
                _crumbs.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.Bold, FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) });
                continue;
            }

            var depth = i;
            var link = new Button
            {
                Content = title,
                Background = Brushes.Transparent,
                Foreground = LinkBrush,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 2),
                FontSize = 16,
            };
            link.Click += (_, _) => PopTo(depth);
            _crumbs.Children.Add(link);
        }
    }
}
