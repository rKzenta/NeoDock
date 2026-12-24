using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NeoDock.App.Settings;
using NeoDock.Core;
using NeoDock.Core.Platform;
using ILauncher = NeoDock.Core.Platform.ILauncher;

namespace NeoDock.App;

/// <summary>
/// One borderless, transparent, topmost window per dock. Built in code (no XAML) to keep
/// the item layout trivially AOT/trim safe.
/// </summary>
public sealed class DockWindow : Window
{
    private const double BarPadding = 6;

    // Packaged apps and other shell objects without a file path are dragged only in this format, not as files.
    private static readonly DataFormat<byte[]> ShellIdList = DataFormat.CreateBytesPlatformFormat("Shell IDList Array");

    private readonly DockConfig _config;
    private readonly DockManager _manager;
    private readonly ILauncher _launcher;
    private readonly IScreenReserver _reserver;
    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly DispatcherTimer _settleTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly DispatcherTimer _reassertTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool _magnifying;
    private TimeSpan _lastFrame;
    private bool _settled;
    private const int EdgeTriggerPx = 3;
    private bool _raised;
    private bool _pressed;
    private ContextMenu? _activeMenu;
    private ItemView? _dragView;
    private int _dragTo;
    private int _dropSlot = -1;
    private bool _dragOver;
    private long? _edgeSince;
    private double? _cursorAlong;
    private PixelRect _windowRect;
    private PixelRect _triggerRect;
    private PixelRect _monitorRect;
    private PixelRect _barRect;
    private double _scaleFactor = 1;
    private DockMarker? _marker;
    private bool _marked;
    private bool _flashing;
    private readonly DispatcherTimer _flashTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private int _lastReservedThickness = -1;
    private NeoDock.Core.Platform.Rect? _reserved;
    private bool BelowMode => _config.AutoHide != AutoHideMode.Never;
    private double Magnification => Math.Max(1, _config.Magnification);
    // Transparent space on the side facing away from the edge for magnification growth and Bounce travel.
    private double Room => _config.IconSize * (Magnification - 1)
        + (_config.ActivationFx == ActivationFx.Bounce ? _config.IconSize * 0.6 : 0);
    // The end icons overhang the bar by half their growth, or by half a slot while a drop gap is open.
    private double AlongRoom => Math.Max(_config.IconSize * (Magnification - 1) / 2, SlotStep / 2);
    private readonly StackPanel _panel = new();
    private readonly Border _bar = new();
    private readonly Border _wrapper = new();
    private readonly List<ItemView> _views = [];

    public DockWindow(DockConfig config, DockManager manager, ILauncher launcher, IScreenReserver reserver)
    {
        _reserver = reserver;
        _config = config;
        _manager = manager;
        _launcher = launcher;

        Title = config.Name;
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        CanResize = false;
        ShowInTaskbar = false;
        Topmost = !BelowMode;
        SizeToContent = SizeToContent.WidthAndHeight;

        // Invisible but hit-testable, so the gaps between icons still receive pointer events.
        _bar.Background = new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0));
        _bar.CornerRadius = new CornerRadius(10);
        _bar.Padding = new Thickness(BarPadding);
        _bar.Child = _panel;
        _bar.ContextMenu = TrackMenu(BuildMenu());
        DragDrop.SetAllowDrop(_bar, true);
        DragDrop.AddDragOverHandler(_bar, OnDragOver);
        DragDrop.AddDragLeaveHandler(_bar, (_, _) => EndDropPreview());
        DragDrop.AddDropHandler(_bar, OnDrop);
        _wrapper.Child = _bar;
        Content = _wrapper;

        Rebuild();
        // While another window covers the dock it gets no pointer events, so the edge touch is
        // detected by polling the global cursor position.
        _pollTimer.Tick += (_, _) => PollCursor();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            _raised = false;
            _edgeSince = null;
            ApplyLayer();
        };
        _bar.PointerMoved += (_, e) =>
        {
            _cursorAlong = Horizontal ? e.GetPosition(_panel).X : e.GetPosition(_panel).Y;
            StartMagnify();
        };
        _bar.PointerExited += (_, _) =>
        {
            _cursorAlong = null;
            StartMagnify();
        };
        _flashTimer.Tick += (_, _) =>
        {
            _flashTimer.Stop();
            _flashing = false;
            UpdateMarker();
        };
        Closed += (_, _) =>
        {
            _pollTimer.Stop();
            _hideTimer.Stop();
            _flashTimer.Stop();
            _marker?.Close();
            _marker = null;
            if (TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0) _reserver.Release(hwnd);
        };
        // Reserving screen space with a transient size (first layout passes report bogus
        // bounds) would make the shell resize the window, so wait until the size is stable.
        _settleTimer.Tick += (_, _) =>
        {
            _settleTimer.Stop();
            _settled = true;
            Reposition();
            _reassertTimer.Stop();
            _reassertTimer.Start();
        };
        // The shell pulls windows into the new work area while it processes reservations
        // (including those of other docks), so re-assert the exact position afterwards.
        _reassertTimer.Tick += (_, _) =>
        {
            _reassertTimer.Stop();
            Reposition();
            ApplyLayer();
        };
        Opened += (_, _) =>
        {
            if (TryGetPlatformHandle()?.Handle is { } h && h != 0)
                NeoDock.Platform.Windows.NativeWindow.MakeDockWindow(h);
            Reposition();
            ApplyLayer();
            _pollTimer.Start();
            _settleTimer.Start();
            if (Screens is { } s) s.Changed += (_, _) => OnDisplayChanged();
        };
        SizeChanged += (_, _) =>
        {
            _settled = false;
            _settleTimer.Stop();
            _settleTimer.Start();
            Reposition();
        };
    }

    private bool Horizontal => _config.Edge is Edge.Top or Edge.Bottom;

    /// <summary>Re-creates all item controls from the current config (size, alpha, items).</summary>
    public void Rebuild()
    {
        _views.Clear();
        _panel.Children.Clear();
        _cursorAlong = null;
        _panel.Orientation = Horizontal ? Orientation.Horizontal : Orientation.Vertical;
        _panel.Spacing = _config.IconSpacing;

        // Transparent room on the side facing away from the edge so Bounce has space to travel.
        var room = Room;
        var along = AlongRoom;
        _wrapper.Padding = _config.Edge switch
        {
            Edge.Bottom => new Thickness(along, room, along, 0),
            Edge.Top => new Thickness(along, 0, along, room),
            Edge.Left => new Thickness(0, along, room, along),
            _ => new Thickness(room, along, 0, along),
        };

        foreach (var item in _config.Items)
        {
            var view = new ItemView(this, item);
            _views.Add(view);
            _panel.Children.Add(view.Control);
        }

        // An empty dock would be invisible; the placeholder keeps it findable and clickable.
        if (_views.Count == 0) _panel.Children.Add(BuildPlaceholder());
    }

    private Control BuildPlaceholder()
    {
        var size = _config.IconSize;
        var box = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.2),
            Background = new SolidColorBrush(Color.FromArgb(0x90, 0x20, 0x20, 0x20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0xC0, 0xE0, 0xE0, 0xE0)),
            BorderThickness = new Thickness(2),
            Opacity = Math.Max(_config.IconAlpha, (byte)96) / 255.0,
            Child = new TextBlock
            {
                Text = "+",
                FontSize = size * 0.6,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        ToolTip.SetTip(box, Loc.S.EmptyDockTip);
        ToolTip.SetPlacement(box, _config.Edge switch
        {
            Edge.Bottom => PlacementMode.Top,
            Edge.Top => PlacementMode.Bottom,
            Edge.Left => PlacementMode.Right,
            _ => PlacementMode.Left,
        });
        ToolTip.SetShowDelay(box, 0);
        box.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left && new Avalonia.Rect(box.Bounds.Size).Contains(e.GetPosition(box)))
                _manager.ShowSettings(_config, null, true);
        };
        return box;
    }

    private static MenuItem MenuEntry(string header, string glyph, Action click) => SettingsControls.MenuEntry(header, glyph, click);

    private ContextMenu BuildMenu()
    {
        var s = Loc.S;
        return new ContextMenu
        {
            ItemsSource = new Control[]
            {
                MenuEntry(s.MenuDockSettings, Glyphs.Gear, ShowSettings),
                MenuEntry(s.MenuAppSettings, Glyphs.Gear, () => _manager.ShowSettings()),
                new Separator(),
                MenuEntry(s.MenuExit, Glyphs.Power, _manager.Shutdown),
            },
        };
    }

    private ContextMenu BuildItemMenu(ItemView view)
    {
        var s = Loc.S;
        var item = view.Item;
        var locate = MenuEntry(s.OpenFileLocation, Glyphs.Folder, () => _manager.RevealTarget(item));
        locate.IsVisible = item.Kind is not (DockItemKind.Link or DockItemKind.App) && !AppNames.IsShellName(item.Path);
        var menu = new ContextMenu
        {
            ItemsSource = new Control[]
            {
                MenuEntry(s.MenuOpen, Glyphs.Play, () => Activate(view)),
                locate,
                new Separator(),
                MenuEntry(s.MenuEditItem, Glyphs.Edit, () => _manager.ShowSettings(_config, item)),
                MenuEntry(s.MenuRemoveItem, Glyphs.Delete, () =>
                {
                    _config.Items.Remove(item);
                    OnItemsEdited();
                }),
                new Separator(),
                MenuEntry(s.MenuDockSettings, Glyphs.Gear, ShowSettings),
                MenuEntry(s.MenuExit, Glyphs.Power, _manager.Shutdown),
            },
        };
        // Whether the file exists can change while the dock runs, so look when the menu opens.
        menu.Opening += (_, _) => locate.IsEnabled = _manager.LocateTarget(item) != null;
        return menu;
    }

    /// <summary>Rebuilds every context menu after the UI language changed.</summary>
    public void RebuildMenus()
    {
        _bar.ContextMenu = TrackMenu(BuildMenu());
        foreach (var view in _views) view.Control.ContextMenu = TrackMenu(BuildItemMenu(view));
    }

    /// <summary>Remembers the open menu so the poll can keep the dock raised and dismiss it on outside clicks.</summary>
    private ContextMenu TrackMenu(ContextMenu menu)
    {
        menu.Opened += (_, _) => _activeMenu = menu;
        menu.Closed += (_, _) =>
        {
            if (_activeMenu == menu) _activeMenu = null;
        };
        return menu;
    }

    /// <summary>Items were changed from the dock itself (menu, drag, drop): apply, persist and refresh open settings pages.</summary>
    private void OnItemsEdited()
    {
        ApplyConfig();
        _manager.NotifyEdited(_config);
    }

    /// <summary>Monitors were added/removed or changed resolution: redo the reservation once the layout settles.</summary>
    private void OnDisplayChanged()
    {
        if (TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0) _reserver.Release(hwnd);
        _lastReservedThickness = -1;
        _reserved = null;
        _settled = false;
        _settleTimer.Stop();
        _settleTimer.Start();
        Reposition();
    }

    public DockConfig Config => _config;

    public void ShowSettings() => _manager.ShowSettings(_config);

    private bool MarkerVisible => _marked || _flashing;

    /// <summary>Keeps the locator arrow on while the dock's settings are open.</summary>
    public void SetMarked(bool marked)
    {
        if (_marked == marked) return;
        _marked = marked;
        UpdateMarker();
    }

    /// <summary>Shows the locator arrow for a few seconds (the "Find" button).</summary>
    public void Flash()
    {
        _flashing = true;
        _flashTimer.Stop();
        _flashTimer.Start();
        UpdateMarker();
    }

    private void UpdateMarker()
    {
        if (MarkerVisible)
        {
            // A dock hidden beneath other windows has to come up to be seen.
            if (BelowMode && !_raised)
            {
                _raised = true;
                ApplyLayer();
            }

            _marker ??= new DockMarker();
            _marker.Point(_barRect, _config.Edge, _scaleFactor);
            _marker.ShowMarker();
        }
        else
        {
            _marker?.HideMarker();
        }
    }

    /// <summary>Applies the (already mutated) config to the live window and persists it.</summary>
    public void ApplyConfig()
    {
        if (TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0) _reserver.Release(hwnd);
        _lastReservedThickness = -1;
        _raised = MarkerVisible && BelowMode;
        _hideTimer.Stop();
        Topmost = !BelowMode;
        Rebuild();
        Reposition();
        ApplyLayer();
        _manager.Save();
    }

    /// <summary>Places the window on its configured monitor, edge and alignment.</summary>
    public void Reposition()
    {
        var screens = Screens.All;
        if (screens.Count == 0) return;

        var screen = ScreenResolver.Resolve(screens, _config)!;
        // Without a reservation the dock floats over the desktop, so stay inside the work area:
        // that leaves the taskbar's strip free when the dock shares its edge.
        var reserving = _config.ReserveScreenSpace && !BelowMode;
        var monitor = screen.Bounds;
        var area = reserving ? monitor : screen.WorkingArea;
        var scale = screen.Scaling;
        var w = (int)Math.Ceiling(Bounds.Width * scale);
        var h = (int)Math.Ceiling(Bounds.Height * scale);
        if (w == 0 || h == 0) return;

        var t = Math.Clamp(_config.AlignmentPercent, 0, 100) / 100.0;
        // Three quarters of the transparent along-edge padding may hang off the screen at 0% / 100%.
        var alongPx = (int)Math.Round(AlongRoom * 0.75 * scale);
        int x, y;
        if (Horizontal)
        {
            x = (int)(area.X + t * area.Width - w / 2.0);
            x = Math.Clamp(x, area.X - alongPx, Math.Max(area.X - alongPx, area.Right - w + alongPx));
            y = _config.Edge == Edge.Top ? area.Y : area.Bottom - h;
        }
        else
        {
            y = (int)(area.Y + t * area.Height - h / 2.0);
            y = Math.Clamp(y, area.Y - alongPx, Math.Max(area.Y - alongPx, area.Bottom - h + alongPx));
            x = _config.Edge == Edge.Left ? area.X : area.Right - w;
        }

        var roomPx = (int)Math.Round(Room * scale);
        var thickness = (Horizontal ? h : w) - roomPx;

        if (_settled && reserving && TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0
                 && _lastReservedThickness != thickness)
        {
            _lastReservedThickness = thickness;
            _reserved = _reserver.Reserve(hwnd, _config.Edge,
                new NeoDock.Core.Platform.Rect(area.X, area.Y, area.Width, area.Height), thickness);
        }

        // Sit inside the reserved strip: the shell may have shifted it to avoid other bars.
        if (reserving && _reserved is { } r)
        {
            switch (_config.Edge)
            {
                case Edge.Top: y = (int)r.Y; break;
                case Edge.Bottom: y = (int)(r.Y + r.Height) - h; break;
                case Edge.Left: x = (int)r.X; break;
                default: x = (int)(r.X + r.Width) - w; break;
            }

            // Along the edge, stay clear of bars that own the corners (taskbar, other docks).
            if (Horizontal)
                x = Math.Clamp(x, (int)r.X, Math.Max((int)r.X, (int)(r.X + r.Width) - w));
            else
                y = Math.Clamp(y, (int)r.Y, Math.Max((int)r.Y, (int)(r.Y + r.Height) - h));
        }

        _windowRect = new PixelRect(x, y, w, h);
        var bar = _bar.Bounds;
        var bx = x + (int)(bar.X * scale);
        var by = y + (int)(bar.Y * scale);
        var bw = (int)Math.Ceiling(bar.Width * scale);
        var bh = (int)Math.Ceiling(bar.Height * scale);
        // The strip sits on the monitor edge itself, not the work-area edge, so a taskbar or
        // another bar on the same side does not move it.
        _triggerRect = _config.Edge switch
        {
            Edge.Left => new PixelRect(monitor.X, by, EdgeTriggerPx, bh),
            Edge.Right => new PixelRect(monitor.Right - EdgeTriggerPx, by, EdgeTriggerPx, bh),
            Edge.Top => new PixelRect(bx, monitor.Y, bw, EdgeTriggerPx),
            _ => new PixelRect(bx, monitor.Bottom - EdgeTriggerPx, bw, EdgeTriggerPx),
        };

        _monitorRect = monitor;
        _barRect = new PixelRect(bx, by, bw, bh);
        _scaleFactor = scale;
        if (MarkerVisible) _marker?.Point(_barRect, _config.Edge, scale);

        var target = new PixelPoint(x, y);
        if (TryGetPlatformHandle()?.Handle is { } handle && handle != 0)
            NeoDock.Platform.Windows.NativeWindow.Move(handle, x, y);
        else if (Position != target)
            Position = target;
    }

    /// <summary>Puts the window on top, or beneath all other windows when the dock is in below-windows mode.</summary>
    private void ApplyLayer()
    {
        if (TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == 0) return;
        if (!BelowMode || _raised)
            NeoDock.Platform.Windows.NativeWindow.Raise(hwnd);
        else
            NeoDock.Platform.Windows.NativeWindow.Lower(hwnd);
    }

    private void PollCursor()
    {
        if (!NeoDock.Platform.Windows.NativeWindow.TryGetCursor(out var cx, out var cy)) return;
        var at = new PixelPoint(cx, cy);

        // Avalonia only closes a menu on clicks inside the app; dismiss it on clicks anywhere else.
        if (_activeMenu is { IsOpen: true } menu && NeoDock.Platform.Windows.NativeWindow.IsMouseButtonDown()
            && !NeoDock.Platform.Windows.NativeWindow.IsOwnWindowAt(cx, cy))
            menu.Close();

        if (!BelowMode) return;

        // Something else (menu focus changes, shell) may have moved us; trust the real z-order over the flag.
        if (TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0
            && _raised != NeoDock.Platform.Windows.NativeWindow.IsTopmost(hwnd))
            ApplyLayer();

        if (!_raised)
        {
            if (!_triggerRect.Contains(at))
            {
                _edgeSince = null;
                return;
            }

            if (NeoDock.Platform.Windows.NativeWindow.IsFullscreenAppOn(
                    _monitorRect.X, _monitorRect.Y, _monitorRect.Right, _monitorRect.Bottom))
            {
                _edgeSince = null;
                return;
            }

            _edgeSince ??= Environment.TickCount64;
            if (Environment.TickCount64 - _edgeSince < _config.RevealDelayMs) return;
            _edgeSince = null;
            _raised = true;
            ApplyLayer();
            return;
        }

        // Stay up while the pointer is over the dock, a menu is open or an item is being dragged.
        if (_windowRect.Contains(at) || _triggerRect.Contains(at) || _pressed || _dragOver || MarkerVisible || _activeMenu is { IsOpen: true })
            _hideTimer.Stop();
        else if (!_hideTimer.IsEnabled)
            _hideTimer.Start();
    }

    /// <summary>Runs the easing on display frames; a DispatcherTimer ticks unevenly (~15.6 ms granularity).</summary>
    private void StartMagnify()
    {
        if (_magnifying) return;
        _magnifying = true;
        _lastFrame = TimeSpan.Zero;
        RequestAnimationFrame(OnMagnifyFrame);
    }

    private void OnMagnifyFrame(TimeSpan now)
    {
        var dt = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Clamp((now - _lastFrame).TotalSeconds, 0, 0.05);
        _lastFrame = now;
        if (StepMagnification(dt))
            RequestAnimationFrame(OnMagnifyFrame);
        else
            _magnifying = false;
    }

    /// <summary>Eases every icon toward its magnification target; returns true while still animating.</summary>
    private bool StepMagnification(double dt)
    {
        var k = 1 - Math.Exp(-dt / 0.06);
        var m = Magnification;
        var half = _config.IconSpacing / 2.0;
        var moving = false;

        for (var i = 0; i < _views.Count; i++)
        {
            // Only the icon under the pointer grows; its slot includes half the gap on each side.
            var b = _views[i].Control.Bounds;
            var start = (Horizontal ? b.X : b.Y) - half;
            var end = (Horizontal ? b.Right : b.Bottom) + half;
            // Nothing grows while an item is being dragged or the pointer is away.
            var target = _dragView == null && _cursorAlong is { } c && c >= start && c < end ? m : 1.0;

            var v = _views[i];
            var diff = target - v.Scale;
            v.Scale = Math.Abs(diff) < 0.002 ? target : v.Scale + diff * k;
            if (v.Scale != target) moving = true;

            // The dragged icon sticks to the pointer; its neighbours slide into the gap.
            if (v == _dragView)
            {
                v.Shift = v.ShiftTarget;
                moving = true;
            }
            else
            {
                var sd = v.ShiftTarget - v.Shift;
                v.Shift = Math.Abs(sd) < 0.3 ? v.ShiftTarget : v.Shift + sd * k;
                if (v.Shift != v.ShiftTarget) moving = true;
            }

            v.Apply(Horizontal);
        }

        return moving;
    }

    private void Activate(ItemView view)
    {
        try
        {
            _launcher.Launch(view.Item);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Launch failed for '{view.Item.Path}': {ex.Message}");
        }

        view.Play(_config.ActivationFx, _config.Edge, _config.IconSize);
    }

    /// <summary>Distance between the starts of two neighbouring icons along the dock.</summary>
    private double SlotStep => _config.IconSize + _config.IconSpacing;

    /// <summary>
    /// Follows a dragged icon: it moves by <paramref name="delta"/> along the dock while the icons it
    /// passes slide one slot aside, so the gap shows where it will land.
    /// </summary>
    private void DragMove(ItemView view, double delta)
    {
        var from = _views.IndexOf(view);
        if (from < 0) return;

        var step = SlotStep;
        delta = Math.Clamp(delta, -from * step, (_views.Count - 1 - from) * step);
        var to = Math.Clamp((int)Math.Round(from + delta / step), 0, _views.Count - 1);

        _dragView = view;
        _dragTo = to;
        view.ShiftTarget = delta;
        for (var i = 0; i < _views.Count; i++)
        {
            if (i == from) continue;
            _views[i].ShiftTarget = from < to && i > from && i <= to ? -step
                : from > to && i >= to && i < from ? step
                : 0;
        }

        StartMagnify();
    }

    /// <summary>Insertion index (0..count) for a pointer position along the dock, by icon midpoints.</summary>
    private int InsertionSlot(double along)
    {
        for (var i = 0; i < _views.Count; i++)
        {
            var b = _views[i].Control.Bounds;
            var mid = Horizontal ? b.X + b.Width / 2 : b.Y + b.Height / 2;
            if (along < mid) return i;
        }

        return _views.Count;
    }

    private static bool CanDrop(DragEventArgs e) =>
        e.DataTransfer.Contains(ShellIdList) || (e.DataTransfer.TryGetFiles() is { } files && files.Any());

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (!CanDrop(e))
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        e.DragEffects = DragDropEffects.Link;
        e.Handled = true;
        _dragOver = true;
        var p = e.GetPosition(_panel);
        ShowDropGap(InsertionSlot(Horizontal ? p.X : p.Y));
    }

    /// <summary>Opens a half-slot gap on each side of <paramref name="slot"/> to show where a dropped item will land.</summary>
    private void ShowDropGap(int slot)
    {
        if (slot == _dropSlot) return;
        _dropSlot = slot;
        var half = SlotStep / 2;
        for (var i = 0; i < _views.Count; i++)
            _views[i].ShiftTarget = i < slot ? -half : half;
        StartMagnify();
    }

    private void EndDropPreview()
    {
        _dragOver = false;
        if (_dropSlot < 0) return;
        _dropSlot = -1;
        foreach (var v in _views) v.ShiftTarget = 0;
        StartMagnify();
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var p = e.GetPosition(_panel);
        var slot = InsertionSlot(Horizontal ? p.X : p.Y);
        var added = new List<DockItem>();
        foreach (var file in e.DataTransfer.TryGetFiles() ?? [])
        {
            if (file.TryGetLocalPath() is { } path) added.Add(_manager.CreateItem(path));
        }

        // File drags carry the ID list too, so it is only read when there were no file paths.
        if (added.Count == 0 && e.DataTransfer.TryGetValue(ShellIdList) is { } idList)
            added = _manager.CreateItems(idList);

        for (var i = 0; i < added.Count; i++)
            _config.Items.Insert(Math.Min(slot + i, _config.Items.Count), added[i]);

        e.Handled = true;
        if (added.Count == 0)
        {
            EndDropPreview(); // closes the gap, so _dropSlot must still be set
            return;
        }

        _dragOver = false;
        _dropSlot = -1;
        OnItemsEdited();
        // Open the editor after the OLE drop call has returned.
        Dispatcher.UIThread.Post(() =>
        {
            if (added.Count == 1) _manager.ShowSettings(_config, added[0]);
            else _manager.ShowSettings(_config, null, true);
        });
    }

    /// <summary>Ends a drag: commits the new order, or slides everything back when cancelled.</summary>
    private void DragEnd(ItemView view, bool commit)
    {
        var from = _views.IndexOf(view);
        var to = _dragTo;
        _dragView = null;

        if (commit && from >= 0 && to != from)
        {
            var item = _config.Items[from];
            _config.Items.RemoveAt(from);
            _config.Items.Insert(to, item);
            OnItemsEdited();
            return;
        }

        foreach (var v in _views) v.ShiftTarget = 0;
        StartMagnify();
    }

    private sealed class ItemView
    {
        private readonly DockWindow _owner;
        private readonly Image _image;
        private readonly Border _flash;
        private readonly TranslateTransform _translate = new();
        private readonly ScaleTransform _scale = new();
        private readonly TranslateTransform _shift = new();
        private DispatcherTimer? _timer;

        public DockItem Item { get; }
        public Control Control { get; }

        /// <summary>Current eased magnification of this icon (1 = resting size).</summary>
        public double Scale { get; set; } = 1;

        /// <summary>Offset along the dock while a drag/drop moves icons aside, eased toward <see cref="ShiftTarget"/>.</summary>
        public double Shift { get; set; }
        public double ShiftTarget { get; set; }

        public void Apply(bool horizontal)
        {
            _scale.ScaleX = _scale.ScaleY = Scale;
            _shift.X = horizontal ? Shift : 0;
            _shift.Y = horizontal ? 0 : Shift;
            // Later siblings paint on top, so lift the growing (or dragged) icon above its neighbours.
            Control.ZIndex = _owner._dragView == this ? 2 : Scale > 1 ? 1 : 0;
        }

        public ItemView(DockWindow owner, DockItem item)
        {
            _owner = owner;
            Item = item;
            var size = owner._config.IconSize;

            // Scale from the docked edge so the icon grows away from it.
            var origin = owner._config.Edge switch
            {
                Edge.Bottom => new RelativePoint(0.5, 1, RelativeUnit.Relative),
                Edge.Top => new RelativePoint(0.5, 0, RelativeUnit.Relative),
                Edge.Left => new RelativePoint(0, 0.5, RelativeUnit.Relative),
                _ => new RelativePoint(1, 0.5, RelativeUnit.Relative),
            };
            _image = new Image
            {
                Width = size,
                Height = size,
                Opacity = owner._config.IconAlpha / 255.0,
            };
            RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.HighQuality);
            // Rasterize at the magnified size so the enlarged icon stays sharp.
            _image.Source = IconImages.Load(owner._manager.Icons, item, (int)Math.Ceiling(size * owner.Magnification));

            // White silhouette of the icon, faded in by Blink; shares the image's transforms via the parent panel.
            _flash = new Border
            {
                Width = size,
                Height = size,
                Background = Brushes.White,
                Opacity = 0,
                IsHitTestVisible = false,
            };
            if (_image.Source is IImageBrushSource brushSource)
            {
                _flash.OpacityMask = new ImageBrush(brushSource) { Stretch = Stretch.Uniform };
            }

            var art = new Panel
            {
                RenderTransformOrigin = origin,
                RenderTransform = new TransformGroup { Children = { _scale, _translate, _shift } },
                Children = { _image, _flash },
            };
            var host = new Border { Background = Brushes.Transparent, Child = art };
            ToolTip.SetTip(host, item.Label);
            // Show the name beside the icon, clear of its magnified size, on the side away from the edge.
            ToolTip.SetPlacement(host, owner._config.Edge switch
            {
                Edge.Bottom => PlacementMode.Top,
                Edge.Top => PlacementMode.Bottom,
                Edge.Left => PlacementMode.Right,
                _ => PlacementMode.Left,
            });
            ToolTip.SetVerticalOffset(host, owner._config.Edge switch
            {
                Edge.Bottom => -(size * (owner.Magnification - 1) + 6),
                Edge.Top => size * (owner.Magnification - 1) + 6,
                _ => 0,
            });
            ToolTip.SetHorizontalOffset(host, owner._config.Edge switch
            {
                Edge.Left => size * (owner.Magnification - 1) + 6,
                Edge.Right => -(size * (owner.Magnification - 1) + 6),
                _ => 0,
            });
            ToolTip.SetShowDelay(host, 0);

            // A press that moves past a small threshold becomes a drag-to-reorder instead of a launch.
            Point? pressAt = null;
            var dragging = false;
            host.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(host).Properties.IsLeftButtonPressed) return;
                pressAt = e.GetPosition(owner._panel);
                dragging = false;
                owner._pressed = true;
                e.Pointer.Capture(host);
            };
            host.PointerMoved += (_, e) =>
            {
                if (pressAt is not { } start || owner._config.Locked) return;
                var now = e.GetPosition(owner._panel);
                if (Math.Abs(now.X - start.X) + Math.Abs(now.Y - start.Y) > 8) dragging = true;
                if (!dragging) return;
                host.Opacity = 0.6;
                owner.DragMove(this, owner.Horizontal ? now.X - start.X : now.Y - start.Y);
            };
            host.PointerReleased += (_, e) =>
            {
                var was = pressAt;
                var wasDragging = dragging;
                pressAt = null;
                dragging = false;
                owner._pressed = false;
                e.Pointer.Capture(null);
                host.Opacity = 1;
                if (was == null || e.InitialPressMouseButton != MouseButton.Left)
                {
                    if (wasDragging) owner.DragEnd(this, false);
                    return;
                }

                if (wasDragging)
                    owner.DragEnd(this, true);
                else if (new Avalonia.Rect(_image.Bounds.Size).Contains(e.GetPosition(_image)))
                    owner.Activate(this); // pressed on the icon but released elsewhere = cancelled
            };
            host.PointerCaptureLost += (_, _) =>
            {
                // Capture taken away mid-drag (e.g. another window grabbed the pointer): put everything back.
                if (!dragging) return;
                pressAt = null;
                dragging = false;
                owner._pressed = false;
                host.Opacity = 1;
                owner.DragEnd(this, false);
            };
            host.ContextMenu = owner.TrackMenu(owner.BuildItemMenu(this));
            Control = host;
        }

        public void Play(ActivationFx fx, Edge edge, int iconSize)
        {
            if (fx == ActivationFx.None) return;
            _timer?.Stop();

            var baseAlpha = _owner._config.IconAlpha / 255.0;
            var start = Environment.TickCount64;
            // Travel away from the docked edge.
            var dir = edge switch { Edge.Bottom => (0, -1), Edge.Top => (0, 1), Edge.Left => (1, 0), _ => (-1, 0) };
            var duration = fx == ActivationFx.Bounce ? 700.0 : 600.0;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _timer.Tick += (_, _) =>
            {
                var t = (Environment.TickCount64 - start) / duration;
                if (t >= 1)
                {
                    _timer!.Stop();
                    _translate.X = _translate.Y = 0;
                    _image.Opacity = baseAlpha;
                    _flash.Opacity = 0;
                    return;
                }

                if (fx == ActivationFx.Bounce)
                {
                    // Three decaying hops.
                    var hop = Math.Abs(Math.Sin(t * Math.PI * 3)) * (1 - t) * iconSize * 0.5;
                    _translate.X = dir.Item1 * hop;
                    _translate.Y = dir.Item2 * hop;
                }
                else
                {
                    // Three white flashes; scaled by the icon alpha so a faded icon doesn't flash brighter than itself.
                    var pulse = 0.5 - 0.5 * Math.Cos(t * Math.PI * 6);
                    _flash.Opacity = baseAlpha * 0.85 * pulse;
                }
            };
            _timer.Start();
        }
    }
}
