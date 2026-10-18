using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace NeoDock.App.Settings;

/// <summary>Small code-built form controls shared by all settings pages.</summary>
internal static class SettingsControls
{
    public static Control Heading(string text) =>
        new TextBlock { Text = text, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 6, 0, 0) };

    public static Control Row(string caption, Control content, double captionWidth = 160) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        Children = { new TextBlock { Text = caption, Width = captionWidth, VerticalAlignment = VerticalAlignment.Center }, content },
    };

    public static Control Slider(string caption, double min, double max, double value, Action<double> set, Action changed)
    {
        var text = new TextBlock { Width = 60, VerticalAlignment = VerticalAlignment.Center, Text = ((int)value).ToString() };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 320 };
        slider.ValueChanged += (_, e) =>
        {
            text.Text = ((int)e.NewValue).ToString();
            set(e.NewValue);
            changed();
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { new TextBlock { Text = caption, Width = 160, VerticalAlignment = VerticalAlignment.Center }, slider, text },
        };
    }

    public static Control Combo(string caption, string[] names, int selected, Action<int> set, Action changed)
    {
        var box = new ComboBox { ItemsSource = names, SelectedIndex = selected, MinWidth = 110 };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            set(box.SelectedIndex);
            changed();
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 0, 14, 0),
            Children = { new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center }, box },
        };
    }

    public static Control Check(string caption, bool value, Action<bool> set, Action changed)
    {
        var box = new CheckBox { Content = caption, IsChecked = value };
        box.IsCheckedChanged += (_, _) =>
        {
            set(box.IsChecked == true);
            changed();
        };
        return box;
    }

    public static Button Button(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Text box bound to a model value; <paramref name="set"/> runs on every edit.</summary>
    public static TextBox Text(string? value, Action<string> set, double width = 440)
    {
        var box = new TextBox { Text = value ?? "", Width = width };
        box.TextChanged += (_, _) => set(box.Text ?? "");
        return box;
    }
}
