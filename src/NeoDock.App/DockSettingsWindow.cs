using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using NeoDock.Core;

namespace NeoDock.App;

/// <summary>
/// Per-dock settings and item editor. Every change is applied to the live dock through
/// <paramref name="changed"/> (which also persists), so sliders act as a live preview.
/// </summary>
public sealed class DockSettingsWindow : Window
{
    private readonly DockConfig _config;
    private readonly Action _changed;
    private readonly ListBox _list = new() { MinHeight = 160 };
    private readonly TextBox _label = new(), _path = new(), _args = new(), _workDir = new(), _icon = new();
    private bool _loading;

    public DockSettingsWindow(DockConfig config, Action changed)
    {
        _config = config;
        _changed = changed;
        Title = $"NeoDock — {config.Name}";
        Width = 620;
        var screen = Screens.Primary;
        Height = screen == null ? 760 : Math.Min(760, screen.WorkingArea.Height / screen.Scaling - 40);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CanResize = false;

        var root = new StackPanel { Margin = new Thickness(16), Spacing = 10 };
        root.Children.Add(BuildDockSettings());
        root.Children.Add(BuildItemEditor());
        Content = new ScrollViewer { Content = root };

        RefreshList(0);
    }

    // ---- Dock-level settings ----

    private Control BuildDockSettings()
    {
        var p = new StackPanel { Spacing = 6 };
        p.Children.Add(new TextBlock { Text = "Dock", FontWeight = Avalonia.Media.FontWeight.Bold });

        var name = new TextBox { Text = _config.Name, Width = 320 };
        name.TextChanged += (_, _) =>
        {
            _config.Name = name.Text ?? "";
            Title = $"NeoDock — {_config.Name}";
            _changed();
        };
        p.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = "Name", Width = 160, VerticalAlignment = VerticalAlignment.Center }, name },
        });
        p.Children.Add(Slider("Icon size", 16, 128, _config.IconSize, v => _config.IconSize = (int)v));
        p.Children.Add(Slider("Icon opacity", 0, 255, _config.IconAlpha, v => _config.IconAlpha = (byte)v));
        p.Children.Add(Slider("Spacing", 0, 32, _config.IconSpacing, v => _config.IconSpacing = (int)v));
        p.Children.Add(Slider("Magnification, %", 100, 200, _config.Magnification * 100, v => _config.Magnification = Math.Round(v) / 100));
        p.Children.Add(Slider("Reveal delay, ms", 0, 1000, _config.RevealDelayMs, v => _config.RevealDelayMs = (int)v));
        p.Children.Add(Slider("Position along edge, %", 0, 100, _config.AlignmentPercent, v => _config.AlignmentPercent = v));

        var edge = Combo("Edge", Enum.GetNames<Edge>(), (int)_config.Edge, i => _config.Edge = (Edge)i);
        var fx = Combo("On launch", Enum.GetNames<ActivationFx>(), (int)_config.ActivationFx, i => _config.ActivationFx = (ActivationFx)i);
        var all = Screens.All;
        var monitors = all.Select(ScreenResolver.Describe).ToArray();
        var current = ScreenResolver.Resolve(all, _config);
        var monitor = Combo("Monitor", monitors, current == null ? -1 : all.ToList().IndexOf(current), i =>
        {
            _config.MonitorIndex = i;
            _config.MonitorDevice = ScreenResolver.DeviceName(all[i]);
        });
        p.Children.Add(new WrapPanel { Children = { edge, fx, monitor } });

        p.Children.Add(Check("Reserve screen space", _config.ReserveScreenSpace, v => _config.ReserveScreenSpace = v));
        p.Children.Add(Check("Stay below windows (raise on edge touch)", _config.AutoHide != AutoHideMode.Never,
            v => _config.AutoHide = v ? AutoHideMode.BelowWindows : AutoHideMode.Never));
        p.Children.Add(Check("Locked (no drag-to-reorder)", _config.Locked, v => _config.Locked = v));
        return p;
    }

    private Control Slider(string caption, double min, double max, double value, Action<double> set)
    {
        var text = new TextBlock { Width = 60, VerticalAlignment = VerticalAlignment.Center, Text = ((int)value).ToString() };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 320 };
        slider.ValueChanged += (_, e) =>
        {
            text.Text = ((int)e.NewValue).ToString();
            set(e.NewValue);
            _changed();
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = caption, Width = 160, VerticalAlignment = VerticalAlignment.Center }, slider, text },
        };
    }

    private Control Combo(string caption, string[] names, int selected, Action<int> set)
    {
        var box = new ComboBox { ItemsSource = names, SelectedIndex = selected, MinWidth = 110 };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            set(box.SelectedIndex);
            _changed();
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 0, 14, 0),
            Children = { new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center }, box },
        };
    }

    private Control Check(string caption, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = caption, IsChecked = value };
        box.IsCheckedChanged += (_, _) =>
        {
            set(box.IsChecked == true);
            _changed();
        };
        return box;
    }

    // ---- Items ----

    private Control BuildItemEditor()
    {
        var p = new StackPanel { Spacing = 6 };
        p.Children.Add(new TextBlock { Text = "Items", FontWeight = Avalonia.Media.FontWeight.Bold });

        _list.SelectionChanged += (_, _) => LoadSelected();
        p.Children.Add(_list);

        var add = new Button { Content = "Add…" };
        add.Click += async (_, _) => await AddItemAsync();
        var remove = Btn("Remove", () => MoveOrRemove(0));
        var up = Btn("Up", () => MoveOrRemove(-1));
        var down = Btn("Down", () => MoveOrRemove(1));
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { add, remove, up, down } });

        p.Children.Add(Field("Label", _label, (it, v) => it.Label = v));
        p.Children.Add(Field("Path", _path, (it, v) => it.Path = v));
        p.Children.Add(Field("Arguments", _args, (it, v) => it.Arguments = Nullable(v)));
        p.Children.Add(Field("Working dir", _workDir, (it, v) => it.WorkingDirectory = Nullable(v)));
        p.Children.Add(Field("Icon path", _icon, (it, v) => it.IconPath = Nullable(v)));
        return p;
    }

    private static string? Nullable(string v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private Button Btn(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => click();
        return b;
    }

    private Control Field(string caption, TextBox box, Action<DockItem, string> set)
    {
        box.Width = 440;
        box.TextChanged += (_, _) =>
        {
            if (_loading || _list.SelectedIndex < 0) return;
            set(_config.Items[_list.SelectedIndex], box.Text ?? "");
            _changed();
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = caption, Width = 100, VerticalAlignment = VerticalAlignment.Center }, box },
        };
    }

    private void RefreshList(int select)
    {
        _list.ItemsSource = _config.Items.Select(i => i.Label).ToList();
        _list.SelectedIndex = _config.Items.Count == 0 ? -1 : Math.Clamp(select, 0, _config.Items.Count - 1);
        LoadSelected();
    }

    private void LoadSelected()
    {
        _loading = true;
        var it = _list.SelectedIndex >= 0 && _list.SelectedIndex < _config.Items.Count ? _config.Items[_list.SelectedIndex] : null;
        _label.Text = it?.Label ?? "";
        _path.Text = it?.Path ?? "";
        _args.Text = it?.Arguments ?? "";
        _workDir.Text = it?.WorkingDirectory ?? "";
        _icon.Text = it?.IconPath ?? "";
        _loading = false;
    }

    private async Task AddItemAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Add item",
            AllowMultiple = true,
        });

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (path == null) continue;
            _config.Items.Add(new DockItem
            {
                Label = System.IO.Path.GetFileNameWithoutExtension(path),
                Path = path,
                WorkingDirectory = System.IO.Path.GetDirectoryName(path),
            });
        }

        RefreshList(_config.Items.Count - 1);
        _changed();
    }

    /// <summary>delta: 0 = remove, otherwise move the selected item by that many slots.</summary>
    private void MoveOrRemove(int delta)
    {
        var i = _list.SelectedIndex;
        if (i < 0) return;

        if (delta == 0)
        {
            _config.Items.RemoveAt(i);
            RefreshList(i);
        }
        else
        {
            var j = i + delta;
            if (j < 0 || j >= _config.Items.Count) return;
            (_config.Items[i], _config.Items[j]) = (_config.Items[j], _config.Items[i]);
            RefreshList(j);
        }

        _changed();
    }
}
