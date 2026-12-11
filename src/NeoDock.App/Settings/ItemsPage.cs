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
    private const int ListIconSize = 32;

    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock) =>
        new(() => Loc.S.Items, () => Build(w, dock), () => w.Manager.Config.Docks.Contains(dock), dock);

    private static Control Build(SettingsWindow w, DockConfig dock)
    {
        var manager = w.Manager;
        var s = Loc.S;
        var p = new StackPanel { Spacing = 12 };
        var list = new StackPanel { Spacing = 2 };

        void Reload()
        {
            list.Children.Clear();
            if (dock.Items.Count == 0)
            {
                list.Children.Add(SettingsControls.EmptyState(Glyphs.List, s.NoItems, s.NoItemsHint));
                return;
            }

            var rows = new List<Control>();
            foreach (var item in dock.Items.ToList()) rows.Add(Row(item));
            list.Children.Add(SettingsControls.Group([.. rows]));
        }

        void Move(DockItem item, int delta)
        {
            var i = dock.Items.IndexOf(item);
            var j = i + delta;
            if (i < 0 || j < 0 || j >= dock.Items.Count) return;
            (dock.Items[i], dock.Items[j]) = (dock.Items[j], dock.Items[i]);
            Reload();
            manager.DockChanged(dock);
        }

        Control Row(DockItem item)
        {
            var image = new Image { Width = ListIconSize, Height = ListIconSize, Source = manager.LoadIcon(item, ListIconSize) };
            var index = dock.Items.IndexOf(item);
            var up = SettingsControls.IconButton(Glyphs.Up, s.MoveUp, () => Move(item, -1));
            up.IsEnabled = index > 0;
            var down = SettingsControls.IconButton(Glyphs.Down, s.MoveDown, () => Move(item, 1));
            down.IsEnabled = index < dock.Items.Count - 1;
            var buttons = SettingsControls.Row(
                up,
                down,
                SettingsControls.IconButton(Glyphs.Edit, s.Edit, () => w.Push(ItemPage.Create(w, dock, item))),
                SettingsControls.IconButton(Glyphs.Delete, s.Remove, () =>
                {
                    dock.Items.Remove(item);
                    Reload();
                    manager.DockChanged(dock);
                }));
            ((StackPanel)buttons).Spacing = 0;

            var subtitle = $"{s.KindNames[(int)item.Kind]} · {item.Path}";
            var card = new SettingsCard(null, string.IsNullOrWhiteSpace(item.Label) ? s.NewItem : item.Label, subtitle, buttons,
                click: () => w.Push(ItemPage.Create(w, dock, item))).TrimDescription();
            return WithIcon(card, image);
        }

        var add = SettingsControls.AccentButton(s.AddItems, async () =>
        {
            var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = s.AddItemsTitle, AllowMultiple = true });
            foreach (var file in files)
            {
                if (file.TryGetLocalPath() is { } path) dock.Items.Add(manager.CreateItem(path));
            }

            if (files.Count == 0) return;
            Reload();
            manager.DockChanged(dock);
        }, Glyphs.Add);

        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { add } };
        var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        status.Classes.Add("secondary");
        if (dock.Items.Any(i => Shortcuts.IsShortcut(i.Path)))
        {
            toolbar.Children.Add(SettingsControls.TextButton(s.ConvertShortcuts, () =>
            {
                var shortcuts = dock.Items.Where(i => Shortcuts.IsShortcut(i.Path)).ToList();
                var failed = shortcuts.Count(i => !manager.ConvertShortcut(i));
                manager.DockChanged(dock);
                if (failed == 0)
                {
                    w.Refresh();
                    return;
                }

                Reload();
                status.Text = s.ShortcutsFailed(failed);
            }, Glyphs.Sync));
            toolbar.Children.Add(status);
        }

        p.Children.Add(toolbar);
        p.Children.Add(list);
        p.Children.Add(SettingsControls.InfoBar(s.DropTip));

        Reload();
        return p;
    }

    /// <summary>Puts the item's real icon in front of a card's text, in place of the glyph column.</summary>
    private static Control WithIcon(SettingsCard card, Image icon)
    {
        var grid = (Grid)card.Child!;
        icon.Margin = new Thickness(0, 0, 14, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Insert(0, icon);
        return card;
    }
}
