using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App;

/// <summary>
/// One borderless, transparent, topmost window per dock. Built in code (no XAML) to keep
/// the item layout trivially AOT/trim safe.
/// </summary>
public sealed class DockWindow : Window
{
    private const double BarPadding = 6;

    private readonly DockConfig _config;
    private readonly IIconProvider _icons;
    private readonly ILauncher _launcher;
    private readonly Action _save;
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
    private long? _edgeSince;
    private double? _cursorAlong;
    private PixelRect _windowRect;
    private PixelRect _triggerRect;
    private int _lastReservedThickness = -1;
    private NeoDock.Core.Platform.Rect? _reserved;
    private bool BelowMode => _config.AutoHide != AutoHideMode.Never;
    private double Magnification => Math.Max(1, _config.Magnification);
    // Transparent space on the side facing away from the edge for magnification growth and Bounce travel.
    private double Room => _config.IconSize * (Magnification - 1)
        + (_config.ActivationFx == ActivationFx.Bounce ? _config.IconSize * 0.6 : 0);
    // Neighbours shift sideways by half the hovered icon's growth; the bar's ends must have room to move.
    private double AlongRoom => _config.IconSize * (Magnification - 1) / 2;
    private readonly StackPanel _panel = new();
    private readonly Border _bar = new();
    private readonly Border _wrapper = new();
    private readonly List<ItemView> _views = [];

    public DockWindow(DockConfig config, IIconProvider icons, ILauncher launcher,
        IScreenReserver reserver, Action save)
    {
        _reserver = reserver;
        _config = config;
        _icons = icons;
        _launcher = launcher;
        _save = save;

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
        _bar.ContextMenu = BuildMenu();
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
        Closed += (_, _) =>
        {
            _pollTimer.Stop();
            _hideTimer.Stop();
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
    }

    private ContextMenu BuildMenu()
    {
        var settings = new MenuItem { Header = "Settings…" };
        settings.Click += (_, _) => ShowSettings();
        var exit = new MenuItem { Header = "Exit NeoDock" };
        exit.Click += (_, _) => (Application.Current?.ApplicationLifetime as
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
        return new ContextMenu { ItemsSource = new[] { settings, exit } };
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

    public void ShowSettings() => new DockSettingsWindow(_config, ApplyConfig).Show();

    /// <summary>Applies the (already mutated) config to the live window and persists it.</summary>
    public void ApplyConfig()
    {
        if (TryGetPlatformHandle()?.Handle is { } hwnd && hwnd != 0) _reserver.Release(hwnd);
        _lastReservedThickness = -1;
        _raised = false;
        _hideTimer.Stop();
        Topmost = !BelowMode;
        Rebuild();
        Reposition();
        ApplyLayer();
        _save();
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
        int x, y;
        if (Horizontal)
        {
            x = (int)(area.X + t * area.Width - w / 2.0);
            x = Math.Clamp(x, area.X, Math.Max(area.X, area.Right - w));
            y = _config.Edge == Edge.Top ? area.Y : area.Bottom - h;
        }
        else
        {
            y = (int)(area.Y + t * area.Height - h / 2.0);
            y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - h));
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
        if (_bar.ContextMenu is { IsOpen: true } menu && NeoDock.Platform.Windows.NativeWindow.IsMouseButtonDown()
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

            _edgeSince ??= Environment.TickCount64;
            if (Environment.TickCount64 - _edgeSince < _config.RevealDelayMs) return;
            _edgeSince = null;
            _raised = true;
            ApplyLayer();
            return;
        }

        // Stay up while the pointer is over the dock, a menu is open or an item is being dragged.
        if (_windowRect.Contains(at) || _triggerRect.Contains(at) || _pressed || _bar.ContextMenu is { IsOpen: true })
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
        var size = _config.IconSize;
        var m = Magnification;
        var half = _config.IconSpacing / 2.0;
        var moving = false;

        var scales = new double[_views.Count];
        for (var i = 0; i < _views.Count; i++)
        {
            // Only the icon under the pointer grows; its slot includes half the gap on each side.
            var b = _views[i].Control.Bounds;
            var start = (Horizontal ? b.X : b.Y) - half;
            var end = (Horizontal ? b.Right : b.Bottom) + half;
            var target = _cursorAlong is { } c && c >= start && c < end ? m : 1.0;

            var v = _views[i];
            var diff = target - v.Scale;
            v.Scale = Math.Abs(diff) < 0.002 ? target : v.Scale + diff * k;
            if (v.Scale != target) moving = true;
            scales[i] = v.Scale;
        }

        // Spread the extra size symmetrically around the bar centre so neighbours make room.
        var total = 0.0;
        foreach (var s in scales) total += (s - 1) * size;
        var before = 0.0;
        for (var i = 0; i < _views.Count; i++)
        {
            var g = (scales[i] - 1) * size;
            _views[i].ApplyMagnification(before + g / 2 - total / 2, Horizontal);
            before += g;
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

    /// <summary>Drops an item at the slot under <paramref name="at"/> (panel coordinates).</summary>
    private void MoveItem(ItemView view, Point at)
    {
        var from = _views.IndexOf(view);
        if (from < 0) return;

        var to = _views.Count - 1;
        for (var i = 0; i < _views.Count; i++)
        {
            var b = _views[i].Control.Bounds;
            var end = Horizontal ? b.Right : b.Bottom;
            if ((Horizontal ? at.X : at.Y) < end) { to = i; break; }
        }

        if (to == from) return;
        var item = _config.Items[from];
        _config.Items.RemoveAt(from);
        _config.Items.Insert(to, item);
        ApplyConfig();
    }

    private static bool TryLoadImageFile(string? path, out Bitmap? bitmap)
    {
        bitmap = null;
        if (string.IsNullOrWhiteSpace(path)) return false;
        var expanded = Environment.ExpandEnvironmentVariables(path).Trim('"');
        var ext = System.IO.Path.GetExtension(expanded).ToLowerInvariant();
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp") || !System.IO.File.Exists(expanded)) return false;
        try
        {
            bitmap = new Bitmap(expanded);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static WriteableBitmap ToAvalonia(IconBitmap icon)
    {
        var bmp = new WriteableBitmap(new PixelSize(icon.Width, icon.Height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using var fb = bmp.Lock();
        System.Runtime.InteropServices.Marshal.Copy(icon.Pixels, 0, fb.Address, icon.Pixels.Length);
        return bmp;
    }

    private sealed class ItemView
    {
        private readonly DockWindow _owner;
        private readonly Image _image;
        private readonly TranslateTransform _translate = new();
        private readonly ScaleTransform _scale = new();
        private readonly TranslateTransform _spread = new();
        private DispatcherTimer? _timer;

        public DockItem Item { get; }
        public Control Control { get; }

        /// <summary>Current eased magnification of this icon (1 = resting size).</summary>
        public double Scale { get; set; } = 1;

        public void ApplyMagnification(double offsetAlong, bool horizontal)
        {
            _scale.ScaleX = _scale.ScaleY = Scale;
            _spread.X = horizontal ? offsetAlong : 0;
            _spread.Y = horizontal ? 0 : offsetAlong;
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
                RenderTransformOrigin = origin,                RenderTransform = new TransformGroup { Children = { _scale, _spread, _translate } },
            };
            RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.HighQuality);
            if (!TryLoadImageFile(item.IconPath, out var fileIcon))
            {
                // Rasterize at the magnified size so the enlarged icon stays sharp.
                var icon = owner._icons.GetIcon(item, (int)Math.Ceiling(size * owner.Magnification));
                if (icon != null) _image.Source = ToAvalonia(icon);
            }
            else
            {
                _image.Source = fileIcon;
            }

            var host = new Border { Background = Brushes.Transparent, Child = _image };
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
                if (dragging) host.Opacity = 0.6;
            };
            host.PointerReleased += (_, e) =>
            {
                var was = pressAt;
                pressAt = null;
                owner._pressed = false;
                e.Pointer.Capture(null);
                host.Opacity = 1;
                if (was == null || e.InitialPressMouseButton != MouseButton.Left) return;

                if (dragging)
                    owner.MoveItem(this, e.GetPosition(owner._panel));
                else
                    owner.Activate(this);
            };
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
                    // Three dips down to 25% of the configured alpha.
                    var pulse = 0.5 + 0.5 * Math.Cos(t * Math.PI * 6);
                    _image.Opacity = baseAlpha * (0.25 + 0.75 * pulse);
                }
            };
            _timer.Start();
        }
    }
}
