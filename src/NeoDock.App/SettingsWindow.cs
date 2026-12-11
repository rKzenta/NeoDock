using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using NeoDock.App.Settings;
using NeoDock.Core;

namespace NeoDock.App;

/// <summary>
/// The single settings window: a sidebar with the docks, General and About, and a page area to the right.
/// A page can open sub-pages (dock › Items › item › icon); they form a navigation stack shown as a breadcrumb
/// header, and clicking a crumb pops back to that page.
/// </summary>
public sealed class SettingsWindow : Window
{
    /// <summary>One level of the navigation stack. <paramref name="Valid"/> turns false once the model object is gone.</summary>
    internal sealed record Page(Func<string> Title, Func<Control> Build, Func<bool> Valid, DockConfig? Dock = null, string? Id = null);

    private readonly List<Page> _stack = [];
    private readonly StackPanel _docksNav = new();
    private readonly StackPanel _bottomNav = new();
    private readonly StackPanel _header = new() { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(20, 18, 28, 8) };
    private readonly ScrollViewer _body = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

    internal DockManager Manager { get; }

    public SettingsWindow(DockManager manager)
    {
        Manager = manager;
        Classes.Add("settings");
        Title = Loc.S.SettingsTitle;
        Width = 980;
        MinWidth = 760;
        MinHeight = 480;
        var screen = Screens.Primary;
        Height = screen == null ? 760 : Math.Min(760, screen.WorkingArea.Height / screen.Scaling - 40);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (AppIcon.Load() is { } icon) Icon = new WindowIcon(icon);

        ApplyTheme();

        var sidebar = new DockPanel { Width = 250, Margin = new Thickness(8, 0) };
        DockPanel.SetDock(_bottomNav, Dock.Bottom);
        _bottomNav.Margin = new Thickness(0, 0, 0, 10);
        sidebar.Children.Add(_bottomNav);
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(10, 16, 10, 14),
            Children =
            {
                new Image { Width = 26, Height = 26, Source = AppIcon.Load() },
                new TextBlock { Text = "NeoDock", FontSize = 16, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
            },
        };
        DockPanel.SetDock(brand, Dock.Top);
        sidebar.Children.Add(brand);
        sidebar.Children.Add(new ScrollViewer { Content = _docksNav, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var content = new DockPanel();
        DockPanel.SetDock(_header, Dock.Top);
        content.Children.Add(_header);
        content.Children.Add(_body);

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        root.Children.Add(sidebar);
        Grid.SetColumn(content, 1);
        root.Children.Add(content);
        Content = root;

        Loc.Changed += OnLanguageChanged;
        Closed += (_, _) => Loc.Changed -= OnLanguageChanged;
        if (Application.Current is { } app)
        {
            app.ActualThemeVariantChanged += OnThemeChanged;
            Closed += (_, _) => app.ActualThemeVariantChanged -= OnThemeChanged;
        }

        ShowDefault();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ActualTransparencyLevelProperty) return;
        if (ActualTransparencyLevel == WindowTransparencyLevel.Mica) Background = Brushes.Transparent;
        else ClearValue(BackgroundProperty);
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ApplyTheme();

    /// <summary>
    /// Mica where Windows has it; otherwise the themed solid background from the window style stays. The neon theme keeps
    /// its own solid background (Mica would tint it with the wallpaper) and turns on the <c>neon</c> accent styles.
    /// </summary>
    private void ApplyTheme()
    {
        var neon = Themes.IsNeon;
        Classes.Set("neon", neon);
        TransparencyLevelHint = neon
            ? [WindowTransparencyLevel.None]
            : [WindowTransparencyLevel.Mica, WindowTransparencyLevel.None];
    }

    private void OnLanguageChanged()
    {
        Title = Loc.S.SettingsTitle;
        Render(false);
    }

    private void ShowDefault() =>
        ShowRoot(Manager.Config.Docks.Count > 0 ? DockPage.Create(this, Manager.Config.Docks[0]) : NoDocksPage.Create(this));

    private void ShowRoot(Page page)
    {
        _stack.Clear();
        _stack.Add(page);
        Render();
    }

    internal void Push(Page page)
    {
        _stack.Add(page);
        Render();
    }

    private void Render(bool toTop = true)
    {
        RefreshHeader();
        Manager.MarkDock(_stack[^1].Dock);
        _body.Content = new Border
        {
            Padding = new Thickness(28, 4, 28, 28),
            Child = new Border { MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Stretch, Child = _stack[^1].Build() },
        };
        if (toTop) Dispatcher.UIThread.Post(_body.ScrollToHome, DispatcherPriority.Loaded);
    }

    /// <summary>Pops pages until the one at <paramref name="depth"/> is on top.</summary>
    internal void PopTo(int depth)
    {
        if (depth < 0 || depth >= _stack.Count) return;
        _stack.RemoveRange(depth + 1, _stack.Count - depth - 1);
        Render();
    }

    internal void Pop() => PopTo(_stack.Count - 2);

    /// <summary>Re-reads the model after a change made outside the window (dock menu, drag, drop, removal).</summary>
    internal void Refresh()
    {
        var firstGone = _stack.FindIndex(p => !p.Valid());
        if (firstGone == 0)
        {
            ShowDefault(); // the dock of the root page was removed
            return;
        }

        if (firstGone > 0) _stack.RemoveRange(firstGone, _stack.Count - firstGone);
        // The set of docks may have changed even if this root page survived (no dock -> first dock, ...).
        if (_stack[0].Id == NoDocksPage.Id && Manager.Config.Docks.Count > 0)
        {
            ShowDefault();
            return;
        }

        Render(false);
    }

    /// <summary>Breadcrumbs and sidebar only (e.g. after renaming a dock); the page itself keeps its focus.</summary>
    internal void RefreshHeader()
    {
        RebuildNav();
        RebuildCrumbs();
    }

    internal void ShowPage(string id)
    {
        if (id == GeneralPage.Id) ShowRoot(GeneralPage.Create(this));
        else if (id == AboutPage.Id) ShowRoot(AboutPage.Create(this));
    }

    /// <summary>Adds a dock and opens its page.</summary>
    internal void AddDock() => ShowRoot(DockPage.Create(this, Manager.AddDock()));

    /// <summary>Navigates to a dock page, or to an item page when <paramref name="item"/> is given.</summary>
    internal void GoTo(DockConfig? dock, DockItem? item = null, bool itemsOnly = false)
    {
        if (dock == null) return;
        _stack.Clear();
        _stack.Add(DockPage.Create(this, dock));
        if (item != null || itemsOnly) _stack.Add(ItemsPage.Create(this, dock));
        if (item != null) _stack.Add(ItemPage.Create(this, dock, item));
        Render();
    }

    private void RebuildNav()
    {
        var s = Loc.S;
        var root = _stack[0];

        _docksNav.Children.Clear();
        _docksNav.Children.Add(NavLabel(s.Docks));
        foreach (var dock in Manager.Config.Docks.ToList())
        {
            var d = dock;
            var nav = NavItem(Glyphs.ForEdge(d.Edge), d.Name, s.ItemsCount(d.Items.Count), root.Dock == d,
                () => ShowRoot(DockPage.Create(this, d)));
            nav.ContextMenu = DockMenu(d, nav);
            _docksNav.Children.Add(nav);
        }

        _docksNav.Children.Add(NavItem(Glyphs.Add, s.AddDock, null, false, AddDock));

        _bottomNav.Children.Clear();
        _bottomNav.Children.Add(NavItem(Glyphs.Gear, s.General, null, root.Id == GeneralPage.Id, () => ShowRoot(GeneralPage.Create(this))));
        _bottomNav.Children.Add(NavItem(Glyphs.Info, s.About, null, root.Id == AboutPage.Id, () => ShowRoot(AboutPage.Create(this))));
    }

    /// <summary>Right-click menu of a dock entry in the sidebar.</summary>
    private ContextMenu DockMenu(DockConfig dock, Control anchor)
    {
        var s = Loc.S;
        var up = SettingsControls.MenuEntry(s.MoveUp, Glyphs.Up, () => { Manager.MoveDock(dock, -1); RefreshHeader(); });
        var down = SettingsControls.MenuEntry(s.MoveDown, Glyphs.Down, () => { Manager.MoveDock(dock, 1); RefreshHeader(); });

        var remove = SettingsControls.MenuEntry(s.RemoveDockMenu, Glyphs.Delete, () =>
        {
            var flyout = SettingsControls.ConfirmFlyout(s.RemoveDockQuestion, s.RemoveDockDetail, s.Remove, true, () =>
            {
                Manager.RemoveDock(dock);
                Refresh();
            });
            // Let the menu finish closing first, otherwise it takes the flyout down with it.
            Dispatcher.UIThread.Post(() => flyout.ShowAt(anchor), DispatcherPriority.Background);
        });
        remove.Header = new TextBlock { Text = s.RemoveDockMenu, Classes = { "danger" } };
        if (remove.Icon is Control icon) icon.Classes.Add("danger");

        var menu = new ContextMenu
        {
            ItemsSource = new Control[]
            {
                SettingsControls.MenuEntry(s.Items, Glyphs.List, () => GoTo(dock, itemsOnly: true)),
                SettingsControls.MenuEntry(s.FindOnScreen, Glyphs.Pin, () => Manager.FlashDock(dock)),
                new Separator(),
                SettingsControls.MenuEntry(s.Duplicate, Glyphs.Copy, () => ShowRoot(DockPage.Create(this, Manager.DuplicateDock(dock)))),
                up,
                down,
                new Separator(),
                remove,
            },
        };
        menu.Opening += (_, _) =>
        {
            var i = Manager.Config.Docks.IndexOf(dock);
            up.IsEnabled = i > 0;
            down.IsEnabled = i >= 0 && i < Manager.Config.Docks.Count - 1;
        };
        return menu;
    }

    private static Control NavLabel(string text)
    {
        var t = new TextBlock { Text = text, Margin = new Thickness(12, 4, 0, 6), FontSize = 12 };
        t.Classes.Add("secondary");
        return t;
    }

    private static Button NavItem(string glyph, string title, string? subtitle, bool selected, Action click)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis } } };
        if (subtitle != null)
        {
            var sub = new TextBlock { Text = subtitle, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            sub.Classes.Add("secondary");
            text.Children.Add(sub);
        }

        var g = SettingsControls.Glyph(glyph, 16);
        g.Width = 28;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { g } };
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var button = new Button { Content = grid };
        button.Classes.Add("flat");
        button.Classes.Add("nav");
        if (selected) button.Classes.Add("selected");
        button.Click += (_, _) => click();
        return button;
    }

    private void RebuildCrumbs()
    {
        _header.Children.Clear();
        if (_stack.Count > 1)
        {
            var back = SettingsControls.IconButton(Glyphs.Back, Loc.S.Back, Pop);
            back.Margin = new Thickness(0, 0, 6, 0);
            back.VerticalAlignment = VerticalAlignment.Center;
            _header.Children.Add(back);
        }

        for (var i = 0; i < _stack.Count; i++)
        {
            var title = _stack[i].Title();
            if (i == _stack.Count - 1)
            {
                _header.Children.Add(new TextBlock
                {
                    Classes = { "pagetitle" },
                    Text = title,
                    FontSize = 26,
                    FontWeight = FontWeight.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(i == 0 ? 8 : 4, 0, 0, 0),
                });
                continue;
            }

            var depth = i;
            var crumb = new Button { Content = new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeight.SemiBold } };
            crumb.Classes.Add("flat");
            crumb.Click += (_, _) => PopTo(depth);
            // Parent crumbs are quieter than the page you are on.
            ((TextBlock)crumb.Content).Classes.Add("secondary");
            _header.Children.Add(crumb);
            var chevron = SettingsControls.Glyph(Glyphs.Chevron, 14);
            chevron.Classes.Add("secondary");
            chevron.Margin = new Thickness(2, 4, 2, 0);
            _header.Children.Add(chevron);
        }
    }
}
