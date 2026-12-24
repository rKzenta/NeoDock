using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App.Settings;

/// <summary>Editor of a single dock item.</summary>
internal static class ItemPage
{
    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock, DockItem item) =>
        new(() => string.IsNullOrWhiteSpace(item.Label) ? Loc.S.NewItem : item.Label,
            () => Build(w, dock, item),
            () => w.Manager.Config.Docks.Contains(dock) && dock.Items.Contains(item), dock);

    private static string? Nullable(string v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private static Control Build(SettingsWindow w, DockConfig dock, DockItem item)
    {
        var manager = w.Manager;
        var s = Loc.S;
        var preview = new Image { Width = 56, Height = 56 };
        SettingsCard? locate = null;
        Button? locateButton = null;
        ToggleSwitch? adminToggle = null, userToggle = null;
        SettingsCard? userCard = null;

        void UpdatePreview() => preview.Source = manager.LoadIcon(item, 56);

        void UpdateLocate()
        {
            if (locate == null || locateButton == null) return;
            var target = manager.LocateTarget(item);
            locate.Description = target ?? s.FileNotFound;
            locateButton.IsEnabled = target != null;
        }

        void Changed() => manager.DockChanged(dock);

        // Header: icon preview and name
        var label = SettingsControls.Text(item.Label, v =>
        {
            item.Label = v;
            w.RefreshHeader();
            Changed();
        }, 360, s.ItemName);
        var hero = new Border { Padding = new Thickness(20, 16) };
        hero.Classes.Add("card");
        hero.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 20,
            Children = { preview, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4, Children = { SmallCaption(s.ItemName), label } } },
        };

        var p = new StackPanel();
        p.Children.Add(hero);

        // Target
        p.Children.Add(SettingsControls.Section(s.Target));
        var cards = new List<Control>
        {
            SettingsControls.ComboCard(Glyphs.Document, s.ItemType, null, s.KindNames, (int)item.Kind, i =>
            {
                if (i == (int)item.Kind) return;
                item.Kind = (DockItemKind)i;
                Changed();
                w.Refresh(); // the cards below depend on the type
            }, () => { }),
        };

        var path = SettingsControls.Text(item.Path, v =>
        {
            item.Path = v;
            UpdatePreview();
            UpdateLocate();
            // Hidden only: the flag survives a path that is edited halfway.
            if (userCard != null) userCard.IsVisible = Shortcuts.CanRunAsDifferentUser(v);
            Changed();
        }, item.Kind switch { DockItemKind.Link => 360, DockItemKind.File => 260, _ => 300 });

        SettingsCard ArgumentsCard(string description) =>
            new(Glyphs.Command, s.Arguments, description,
                SettingsControls.Text(item.Arguments, v => { item.Arguments = Nullable(v); Changed(); }, 300));

        // The two switches exclude each other. The model flag is cleared too, as the other card may be missing.
        SettingsCard AdminCard() =>
            SettingsControls.ToggleCard(Glyphs.Lock, s.RunAsAdmin, s.RunAsAdminDesc, item.RunAsAdmin, v =>
            {
                item.RunAsAdmin = v;
                if (!v) return;
                item.RunAsDifferentUser = false;
                if (userToggle != null) userToggle.IsChecked = false;
            }, Changed, out adminToggle);

        SettingsCard UserCard() =>
            SettingsControls.ToggleCard(Glyphs.Contact, s.RunAsDifferentUser, s.RunAsDifferentUserDesc, item.RunAsDifferentUser, v =>
            {
                item.RunAsDifferentUser = v;
                if (!v) return;
                item.RunAsAdmin = false;
                if (adminToggle != null) adminToggle.IsChecked = false;
            }, Changed, out userToggle);

        switch (item.Kind)
        {
            case DockItemKind.Program:
                cards.Add(new SettingsCard(Glyphs.Play, s.Program, s.ProgramDesc,
                    SettingsControls.Row(path, BrowseButton(w, path, s.ChooseProgram, null))));
                cards.Add(ArgumentsCard(s.ArgumentsDesc));
                var workDir = SettingsControls.Text(item.WorkingDirectory, v => { item.WorkingDirectory = Nullable(v); Changed(); }, 260);
                cards.Add(new SettingsCard(Glyphs.Folder, s.WorkingDir, s.WorkingDirDesc,
                    SettingsControls.Row(workDir, FolderButton(w, workDir, s.ChooseFolder))));
                cards.Add(AdminCard());
                userCard = UserCard();
                userCard.IsVisible = Shortcuts.CanRunAsDifferentUser(item.Path);
                cards.Add(userCard);
                break;
            case DockItemKind.App:
                cards.Add(new SettingsCard(Glyphs.Apps, s.App, s.AppDesc,
                    SettingsControls.Row(path, SettingsControls.TextButton(s.Choose, () => w.Push(InstalledAppsPage.Create(w, dock, item))))));
                cards.Add(ArgumentsCard(s.AppArgumentsDesc));
                if (manager.Apps.CanElevate(item.Path)) cards.Add(AdminCard());
                break;
            case DockItemKind.File:
                cards.Add(new SettingsCard(Glyphs.Document, s.FileOrFolder, s.FileOrFolderDesc,
                    SettingsControls.Row(path, BrowseButton(w, path, s.ChooseFile, null), FolderButton(w, path, s.ChooseFolder))));
                break;
            default:
                cards.Add(new SettingsCard(Glyphs.Link, s.Url, s.UrlDesc, path));
                break;
        }

        if (item.Kind is not (DockItemKind.Link or DockItemKind.App) && !AppNames.IsShellName(item.Path))
        {
            locateButton = SettingsControls.TextButton(s.Open, () => manager.RevealTarget(item));
            locate = new SettingsCard(Glyphs.Folder, s.OpenFileLocation, null, locateButton).TrimDescription();
            cards.Add(locate);
            UpdateLocate();
        }

        p.Children.Add(SettingsControls.Group([.. cards]));

        // A leftover shortcut path can be turned into a self-contained item.
        if (Shortcuts.IsShortcut(item.Path))
        {
            var note = SettingsControls.InfoBar(s.ShortcutNote, SettingsControls.TextButton(s.ConvertToStandalone, () =>
            {
                if (manager.ConvertShortcut(item))
                {
                    Changed();
                    w.Refresh();
                }
            }));
            note.Margin = new Thickness(0, 8, 0, 0);
            p.Children.Add(note);
        }

        // Icon
        p.Children.Add(SettingsControls.Section(s.IconSection));
        var icon = SettingsControls.Text(item.IconPath, v =>
        {
            item.IconPath = Nullable(v);
            UpdatePreview();
            Changed();
        }, 230);
        var iconTypes = new[]
        {
            new FilePickerFileType(s.IconFilesFilter)
            {
                Patterns = ["*.ico", "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.exe", "*.dll", "*.icl", "*.cpl", "*.ocx"],
            },
        };
        var browseIcon = BrowseButton(w, icon, s.ChooseIconTitle, iconTypes, picked =>
        {
            // Files holding several icons open the picker right away.
            if (manager.Icons.CountIcons(picked) > 1) w.Push(IconPickerPage.Create(w, dock, item, picked));
        });
        var pick = SettingsControls.TextButton(s.Choose, () =>
        {
            var file = IconPickerPage.Split(item.IconPath).File;
            if (string.IsNullOrWhiteSpace(file)) file = item.Kind == DockItemKind.Program ? item.Path.Trim('"') : "";
            if (string.IsNullOrWhiteSpace(file)) file = @"%SystemRoot%\System32\shell32.dll";
            w.Push(IconPickerPage.Create(w, dock, item, file));
        });
        p.Children.Add(SettingsControls.Group(
            new SettingsCard(Glyphs.Picture, s.IconFile, s.IconFileDesc,
                SettingsControls.Row(icon, browseIcon, SettingsControls.IconButton(Glyphs.Undo, s.ResetIcon, () => icon.Text = ""))),
            new SettingsCard(Glyphs.Color, s.IconsFromFile, s.IconsFromFileDesc, pick)));

        var remove = new SettingsCard(Glyphs.Delete, s.RemoveItem, s.RemoveItemDesc, SettingsControls.DangerButton(s.Remove, () =>
        {
            dock.Items.Remove(item);
            Changed();
            w.Pop();
        }));
        remove.Margin = new Thickness(0, 28, 0, 0);
        p.Children.Add(remove);

        UpdatePreview();
        return p;
    }

    private static TextBlock SmallCaption(string text)
    {
        var t = new TextBlock { Text = text };
        t.Classes.Add("secondary");
        t.Classes.Add("caption");
        return t;
    }

    private static Button BrowseButton(SettingsWindow w, TextBox box, string title, IReadOnlyList<FilePickerFileType>? types, Action<string>? onPicked = null)
    {
        var browse = SettingsControls.TextButton(Loc.S.Browse, () => { });
        browse.Click += async (_, _) =>
        {
            var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = types });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } picked)
            {
                box.Text = picked;
                onPicked?.Invoke(picked);
            }
        };
        return browse;
    }

    private static Button FolderButton(SettingsWindow w, TextBox box, string title)
    {
        var pick = SettingsControls.TextButton(Loc.S.Folder, () => { });
        pick.Click += async (_, _) =>
        {
            var folders = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
            if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } picked) box.Text = picked;
        };
        return pick;
    }
}
