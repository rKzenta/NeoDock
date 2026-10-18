using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>Grid of all icons stored in one file; picking one stores "file,index" as the item's icon path.</summary>
internal static class IconPickerPage
{
    private const int CellIcon = 40;
    private const int BatchSize = 24;

    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock, DockItem item, string file) =>
        new(() => "Choose icon",
            () => Build(w, dock, item, file),
            () => w.Manager.Config.Docks.Contains(dock) && dock.Items.Contains(item), dock);

    /// <summary>Splits "path,index"; an index is only taken when the whole string is not an existing file.</summary>
    public static (string File, int Index) Split(string? iconPath)
    {
        var s = Environment.ExpandEnvironmentVariables(iconPath ?? "").Trim('"');
        var comma = s.LastIndexOf(',');
        if (comma > 0 && int.TryParse(s[(comma + 1)..], out var index) && !System.IO.File.Exists(s))
            return (iconPath![..iconPath!.LastIndexOf(',')].Trim('"'), index);
        return ((iconPath ?? "").Trim('"'), 0);
    }

    private static Control Build(SettingsWindow w, DockConfig dock, DockItem item, string file)
    {
        var manager = w.Manager;
        var count = manager.Icons.CountIcons(file);
        var current = Split(item.IconPath);
        var selected = string.Equals(current.File, file, StringComparison.OrdinalIgnoreCase) ? current.Index : -1;

        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(new TextBlock { Text = file, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

        var quick = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var name in new[] { "shell32.dll", "imageres.dll" })
        {
            var path = @"%SystemRoot%\System32\" + name;
            quick.Children.Add(SettingsControls.Button(name, () =>
            {
                w.Pop(); // replace this picker so one click on an icon returns to the item
                w.Push(Create(w, dock, item, path));
            }));
        }

        p.Children.Add(quick);
        if (count == 0)
        {
            p.Children.Add(new TextBlock { Text = "No icons found in this file.", Opacity = 0.6 });
            return p;
        }

        var grid = new WrapPanel();
        p.Children.Add(new ScrollViewer { MaxHeight = 380, Content = grid });

        var next = 0;
        void AddBatch()
        {
            // A rebuilt page replaces this one; stop filling a grid nobody sees.
            if (TopLevel.GetTopLevel(grid) == null && next > 0) return;
            for (var end = Math.Min(next + BatchSize, count); next < end; next++)
            {
                var index = next;
                var bmp = manager.Icons.GetIcon(file, index, CellIcon);
                var image = new Image { Width = CellIcon, Height = CellIcon };
                if (bmp != null) image.Source = IconImages.ToAvalonia(bmp);
                var cell = new Button
                {
                    Width = CellIcon + 16, Height = CellIcon + 16, Margin = new Thickness(2), Padding = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Content = image,
                    Background = index == selected ? Brushes.DodgerBlue : Brushes.Transparent,
                };
                ToolTip.SetTip(cell, index.ToString());
                cell.Click += (_, _) =>
                {
                    item.IconPath = index == 0 ? file : $"{file},{index}";
                    manager.DockChanged(dock);
                    w.Pop(); // re-renders the item page with the new icon
                };
                grid.Children.Add(cell);
            }

            if (next < count) Dispatcher.UIThread.Post(AddBatch, DispatcherPriority.Background);
        }

        Dispatcher.UIThread.Post(AddBatch, DispatcherPriority.Background);
        return p;
    }
}
