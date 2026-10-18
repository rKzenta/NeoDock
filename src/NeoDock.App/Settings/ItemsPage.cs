using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App.Settings;

/// <summary>Items of one dock: add, remove, reorder and open the item editor.</summary>
internal static class ItemsPage
{
    private const int ListIconSize = 24;

    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock) =>
        new(() => "Items", () => Build(w, dock), () => w.Manager.Config.Docks.Contains(dock), dock);

    private static Control Build(SettingsWindow w, DockConfig dock)
    {
        var manager = w.Manager;
        var list = new ListBox { MinHeight = 240 };
        var p = new StackPanel { Spacing = 8 };

        void Reload(int select)
        {
            list.ItemsSource = dock.Items.Select(i => Row(manager, i)).ToList();
            list.SelectedIndex = dock.Items.Count == 0 ? -1 : Math.Clamp(select, 0, dock.Items.Count - 1);
        }

        void Open()
        {
            if (list.SelectedIndex >= 0) w.Push(ItemPage.Create(w, dock, dock.Items[list.SelectedIndex]));
        }

        void Move(int delta)
        {
            var i = list.SelectedIndex;
            var j = i + delta;
            if (i < 0 || j < 0 || j >= dock.Items.Count) return;
            (dock.Items[i], dock.Items[j]) = (dock.Items[j], dock.Items[i]);
            Reload(j);
            manager.DockChanged(dock);
        }

        list.DoubleTapped += (_, _) => Open();

        var add = SettingsControls.Button("Add…", () => { });
        add.Click += async (_, _) =>
        {
            var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Add item", AllowMultiple = true });
            foreach (var file in files)
            {
                if (file.TryGetLocalPath() is { } path) dock.Items.Add(manager.CreateItem(path));
            }

            Reload(dock.Items.Count - 1);
            manager.DockChanged(dock);
        };

        var remove = SettingsControls.Button("Remove", () =>
        {
            var i = list.SelectedIndex;
            if (i < 0) return;
            dock.Items.RemoveAt(i);
            Reload(i);
            manager.DockChanged(dock);
        });

        p.Children.Add(list);
        p.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                add,
                SettingsControls.Button("Edit ›", Open),
                remove,
                SettingsControls.Button("Up", () => Move(-1)),
                SettingsControls.Button("Down", () => Move(1)),
            },
        });
        if (dock.Items.Any(i => Shortcuts.IsShortcut(i.Path)))
        {
            var status = new TextBlock { Opacity = 0.6 };
            p.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    SettingsControls.Button("Convert shortcuts", () =>
                    {
                        var shortcuts = dock.Items.Where(i => Shortcuts.IsShortcut(i.Path)).ToList();
                        var failed = shortcuts.Count(i => !manager.ConvertShortcut(i));
                        manager.DockChanged(dock);
                        if (failed == 0)
                        {
                            w.Refresh();
                            return;
                        }

                        Reload(list.SelectedIndex);
                        status.Text = $"{failed} shortcut(s) could not be read.";
                    }),
                    status,
                },
            });
        }

        p.Children.Add(new TextBlock { Text = "Tip: drop files from Explorer straight onto the dock to add them.", Opacity = 0.6 });

        Reload(0);
        return p;
    }

    private static Control Row(DockManager manager, DockItem item)
    {
        var image = new Image { Width = ListIconSize, Height = ListIconSize, Source = manager.LoadIcon(item, ListIconSize) };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { image, new TextBlock { Text = item.Label, VerticalAlignment = VerticalAlignment.Center } },
        };
    }
}
