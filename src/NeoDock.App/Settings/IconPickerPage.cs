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
        new(() => Loc.S.ChooseIconTitle,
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
        var s = Loc.S;
        var count = manager.Icons.CountIcons(file);
        var current = Split(item.IconPath);
        var selected = string.Equals(current.File, file, StringComparison.OrdinalIgnoreCase) ? current.Index : -1;

        var p = new StackPanel { Spacing = 12 };

        // The file being browsed, and one-click switches to the system icon libraries.
        var quick = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var name in new[] { "shell32.dll", "imageres.dll" })
        {
            var path = @"%SystemRoot%\System32\" + name;
            quick.Children.Add(SettingsControls.TextButton(name, () =>
            {
                w.Pop(); // replace this picker so one click on an icon returns to the item
                w.Push(Create(w, dock, item, path));
            }));
        }

        p.Children.Add(new SettingsCard(Glyphs.Picture, file, s.PickerHint, quick).TrimDescription());

        if (count == 0)
        {
            p.Children.Add(SettingsControls.EmptyState(Glyphs.Picture, s.NoIcons, null));
            return p;
        }

        var grid = new WrapPanel();
        var frame = new Border { Padding = new Thickness(10), Child = new ScrollViewer { MaxHeight = 420, Content = grid } };
        frame.Classes.Add("card");
        p.Children.Add(frame);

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
                    Width = CellIcon + 18,
                    Height = CellIcon + 18,
                    Margin = new Thickness(2),
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Content = image,
                };
                cell.Classes.Add("cell");
                if (index == selected) cell.Classes.Add("selected");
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
