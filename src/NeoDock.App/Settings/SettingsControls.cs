using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>Code points of the Segoe Fluent Icons / Segoe MDL2 Assets font used for every glyph in the UI.</summary>
internal static class Glyphs
{
    public const string Back = "", Chevron = "", Add = "", Delete = "", Edit = "",
        Up = "", Down = "", Folder = "", Gear = "", Info = "", Globe = "",
        Pin = "", Power = "", Monitor = "", Color = "", Layers = "", Lock = "",
        Zoom = "", Clock = "", FullScreen = "", Picture = "", Play = "", Undo = "",
        Code = "", Rename = "", Document = "", Link = "", Command = "", Sync = "", List = "";

    public const string Download = "";

    public const string Copy = "";

    public const string Apps = "\uE71D"; // AllApps

    public const string Contact = "\uE77B"; // Contact

    /// <summary>Arrow pointing at the screen edge the dock sits on.</summary>
    public static string ForEdge(Edge edge) => edge switch
    {
        Edge.Left => "",
        Edge.Top => "",
        Edge.Right => "",
        _ => "",
    };

    public static string ForKind(DockItemKind kind) => kind switch
    {
        DockItemKind.Program => Play,
        DockItemKind.File => Document,
        DockItemKind.App => Apps,
        _ => Link,
    };
}

/// <summary>A settings row in the Windows 11 style: optional glyph, title with a description underneath, and a control on the right.</summary>
internal sealed class SettingsCard : Border
{
    private readonly TextBlock _description;

    public SettingsCard(string? glyph, string title, string? description = null, Control? action = null, Action? click = null)
    {
        Classes.Add("card");
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };

        if (glyph != null)
        {
            var g = SettingsControls.Glyph(glyph, 18);
            g.Width = 32;
            g.Margin = new Thickness(0, 0, 12, 0);
            grid.Children.Add(g);
        }

        _description = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap, IsVisible = !string.IsNullOrEmpty(description), Text = description };
        _description.Classes.Add("secondary");
        _description.Classes.Add("caption");
        var text = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = title, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, _description },
        };
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        if (action != null)
        {
            action.VerticalAlignment = VerticalAlignment.Center;
            action.HorizontalAlignment = HorizontalAlignment.Right;
            action.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(action, 2);
            grid.Children.Add(action);
        }

        Child = grid;

        if (click != null)
        {
            Classes.Add("clickable");
            PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Left && new Rect(Bounds.Size).Contains(e.GetPosition(this))) click();
            };
        }
    }

    /// <summary>Keeps a long description (a file path) on one line, cut with an ellipsis.</summary>
    public SettingsCard TrimDescription()
    {
        _description.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        _description.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        return this;
    }

    /// <summary>The secondary line under the title; hidden while empty.</summary>
    public string? Description
    {
        get => _description.Text;
        set
        {
            _description.Text = value;
            _description.IsVisible = !string.IsNullOrEmpty(value);
        }
    }
}

/// <summary>Small code-built form controls shared by all settings pages.</summary>
internal static class SettingsControls
{
    public static TextBlock Glyph(string glyph, double size = 16)
    {
        var t = new TextBlock { Text = glyph, FontSize = size };
        t.Classes.Add("glyph");
        return t;
    }

    public static Control Section(string title)
    {
        var t = new TextBlock { Text = title };
        t.Classes.Add("section");
        return t;
    }

    /// <summary>Stacks cards with a thin gap and rounds only the outer corners of the first and last one.</summary>
    public static Control Group(params Control[] cards)
    {
        var panel = new StackPanel { Spacing = 2 };
        for (var i = 0; i < cards.Length; i++)
        {
            if (cards[i] is Border b)
            {
                b.CornerRadius = new CornerRadius(i == 0 ? 6 : 2, i == 0 ? 6 : 2, i == cards.Length - 1 ? 6 : 2, i == cards.Length - 1 ? 6 : 2);
            }

            panel.Children.Add(cards[i]);
        }

        return panel;
    }

    public static Control Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in controls) row.Children.Add(c);
        return row;
    }

    public static SettingsCard SliderCard(string glyph, string title, string? description, double min, double max, double value,
        string unit, Action<double> set, Action changed)
    {
        var text = new TextBlock { Width = 70, TextAlignment = Avalonia.Media.TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        text.Classes.Add("secondary");
        void Show(double v) => text.Text = $"{(int)Math.Round(v)} {unit}".TrimEnd();

        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 220, VerticalAlignment = VerticalAlignment.Center };
        Show(value);
        slider.ValueChanged += (_, e) =>
        {
            Show(e.NewValue);
            set(e.NewValue);
            changed();
        };
        return new SettingsCard(glyph, title, description, Row(slider, text));
    }

    public static SettingsCard ToggleCard(string glyph, string title, string? description, bool value, Action<bool> set, Action changed) =>
        ToggleCard(glyph, title, description, value, set, changed, out _);

    /// <summary>Also hands out the switch, for pages whose switches depend on each other.</summary>
    public static SettingsCard ToggleCard(string glyph, string title, string? description, bool value, Action<bool> set, Action changed,
        out ToggleSwitch toggle)
    {
        // The switch is the whole control: no On/Off caption and no reserved width for one.
        var box = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "", MinWidth = 0 };
        box.IsCheckedChanged += (_, _) =>
        {
            set(box.IsChecked == true);
            changed();
        };
        toggle = box;
        return new SettingsCard(glyph, title, description, box);
    }

    public static SettingsCard ComboCard(string glyph, string title, string? description, IReadOnlyList<string> names, int selected,
        Action<int> set, Action changed)
    {
        var box = new ComboBox { ItemsSource = names, SelectedIndex = selected, MinWidth = 200 };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            set(box.SelectedIndex);
            changed();
        };
        return new SettingsCard(glyph, title, description, box);
    }

    /// <summary>One-of-N toggle buttons (the segmented control of Windows 11 settings).</summary>
    public static Control Segmented(IReadOnlyList<string> labels, int selected, Action<int> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var buttons = new List<ToggleButton>();
        var current = selected;
        for (var i = 0; i < labels.Count; i++)
        {
            var index = i;
            var button = new ToggleButton { Content = labels[i], IsChecked = i == selected };
            button.Classes.Add("seg");
            button.Click += (_, _) =>
            {
                // Clicking the active segment would switch it off; it stays on.
                foreach (var other in buttons) other.IsChecked = other == button;
                if (current == index) return;
                current = index;
                set(index);
            };
            buttons.Add(button);
            row.Children.Add(button);
        }

        return row;
    }

    public static Button TextButton(string text, Action click, string? glyph = null)
    {
        var b = new Button();
        if (glyph == null)
        {
            b.Content = text;
        }
        else
        {
            b.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { Glyph(glyph, 14), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } },
            };
        }

        b.Click += (_, _) => click();
        return b;
    }

    public static Button AccentButton(string text, Action click, string? glyph = null)
    {
        var b = TextButton(text, click, glyph);
        b.Classes.Add("accent");
        return b;
    }

    public static Button DangerButton(string text, Action click, string? glyph = null)
    {
        var b = TextButton(text, click, glyph);
        b.Classes.Add("danger");
        return b;
    }

    /// <summary>A flat button showing only a glyph, with its meaning as a tooltip.</summary>
    public static Button IconButton(string glyph, string tooltip, Action click)
    {
        var b = new Button { Content = Glyph(glyph, 14), Padding = new Thickness(10, 8) };
        b.Classes.Add("flat");
        ToolTip.SetTip(b, tooltip);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Puts a real icon in front of a card's text, in place of the glyph column.</summary>
    public static Control WithIcon(SettingsCard card, Image icon)
    {
        var grid = (Grid)card.Child!;
        icon.Margin = new Thickness(0, 0, 14, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Insert(0, icon);
        return card;
    }

    /// <summary>A button that asks "are you sure" in a small flyout before running a destructive action.</summary>
    public static Button ConfirmButton(string text, string question, string detail, string confirm, Action onConfirm, string? glyph = null)
    {
        var button = TextButton(text, () => { }, glyph);
        AttachConfirmFlyout(button, question, detail, confirm, true, onConfirm);
        return button;
    }

    /// <summary>
    /// Gives <paramref name="trigger"/> a Windows 11 style confirmation flyout: title, explanation and an equal-width
    /// Cancel / confirm button pair. <paramref name="danger"/> picks a red confirm button instead of the accent one.
    /// </summary>
    public static void AttachConfirmFlyout(Button trigger, string title, string detail, string confirm, bool danger, Action onConfirm) =>
        trigger.Flyout = ConfirmFlyout(title, detail, confirm, danger, onConfirm);

    /// <summary>The flyout itself, for callers that open it from somewhere else than a button click (e.g. a context menu).</summary>
    public static Flyout ConfirmFlyout(string title, string detail, string confirm, bool danger, Action onConfirm)
    {
        var s = Loc.S;
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };

        var heading = new TextBlock { Text = title, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.SemiBold, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        var body = new TextBlock { Text = detail, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        body.Classes.Add("secondary");

        void Confirmed()
        {
            flyout.Hide();
            onConfirm();
        }

        var cancel = TextButton(s.Cancel, flyout.Hide);
        var ok = danger ? DangerButton(confirm, Confirmed) : AccentButton(confirm, Confirmed);
        foreach (var b in new[] { cancel, ok })
        {
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
        }

        var buttons = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        Grid.SetColumn(ok, 1);
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);

        flyout.Content = new StackPanel
        {
            Width = 300,
            Spacing = 6,
            Children = { heading, body, buttons },
        };
        return flyout;
    }

    /// <summary>A context-menu entry with a glyph icon.</summary>
    public static MenuItem MenuEntry(string header, string glyph, Action click)
    {
        var entry = new MenuItem { Header = header, Icon = Glyph(glyph, 14) };
        entry.Click += (_, _) => click();
        return entry;
    }

    /// <summary>A note with an accent glyph; <paramref name="action"/> is an optional button on the right.</summary>
    public static SettingsCard InfoBar(string text, Control? action = null)
    {
        var card = new SettingsCard(Glyphs.Info, text, null, action);
        card.MinHeight = 48;
        return card;
    }

    public static Control EmptyState(string glyph, string title, string? hint)
    {
        var icon = Glyph(glyph, 40);
        icon.Classes.Add("secondary");
        var panel = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 48),
            Children = { icon, new TextBlock { Text = title, FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center } },
        };
        if (!string.IsNullOrEmpty(hint))
        {
            var h = new TextBlock { Text = hint, TextAlignment = Avalonia.Media.TextAlignment.Center, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 380 };
            h.Classes.Add("secondary");
            panel.Children.Add(h);
        }

        return panel;
    }

    /// <summary>Text box bound to a model value; <paramref name="set"/> runs on every edit.</summary>
    public static TextBox Text(string? value, Action<string> set, double width = 300, string? watermark = null)
    {
        var box = new TextBox { Text = value ?? "", Width = width, PlaceholderText = watermark };
        box.TextChanged += (_, _) => set(box.Text ?? "");
        return box;
    }
}
