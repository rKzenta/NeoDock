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
        new(() => string.IsNullOrWhiteSpace(item.Label) ? "New item" : item.Label,
            () => Build(w, dock, item),
            () => w.Manager.Config.Docks.Contains(dock) && dock.Items.Contains(item), dock);

    private static string? Nullable(string v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private static Control Build(SettingsWindow w, DockConfig dock, DockItem item)
    {
        var manager = w.Manager;
        var preview = new Image { Width = 48, Height = 48, HorizontalAlignment = HorizontalAlignment.Left };
        void UpdatePreview() => preview.Source = manager.LoadIcon(item, 48);
        void Changed() => manager.DockChanged(dock);

        var label = SettingsControls.Text(item.Label, v =>
        {
            item.Label = v;
            w.RefreshCrumbs();
            Changed();
        });
        var path = SettingsControls.Text(item.Path, v =>
        {
            item.Path = v;
            UpdatePreview();
            Changed();
        }, 340);
        var args = SettingsControls.Text(item.Arguments, v => { item.Arguments = Nullable(v); Changed(); });
        var workDir = SettingsControls.Text(item.WorkingDirectory, v => { item.WorkingDirectory = Nullable(v); Changed(); });
        var icon = SettingsControls.Text(item.IconPath, v =>
        {
            item.IconPath = Nullable(v);
            UpdatePreview();
            Changed();
        }, 340);

        var kind = new ComboBox { ItemsSource = KindNames, SelectedIndex = (int)item.Kind, MinWidth = 160 };
        kind.SelectionChanged += (_, _) =>
        {
            if (kind.SelectedIndex < 0 || kind.SelectedIndex == (int)item.Kind) return;
            item.Kind = (DockItemKind)kind.SelectedIndex;
            Changed();
            w.Refresh(); // the rows below depend on the type
        };

        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(SettingsControls.Row("Icon", preview, 100));
        p.Children.Add(SettingsControls.Row("Type", kind, 100));
        p.Children.Add(SettingsControls.Row("Label", label, 100));
        switch (item.Kind)
        {
            case DockItemKind.Program:
                p.Children.Add(SettingsControls.Row("Program", WithBrowse(w, path, "Choose program", null), 100));
                p.Children.Add(SettingsControls.Row("Arguments", args, 100));
                p.Children.Add(SettingsControls.Row("Working dir", workDir, 100));
                p.Children.Add(SettingsControls.Check("Run as administrator", item.RunAsAdmin, v => item.RunAsAdmin = v, Changed));
                break;
            case DockItemKind.File:
                p.Children.Add(SettingsControls.Row("File or folder", WithBrowse(w, path, "Choose file", null, folder: true), 100));
                break;
            default:
                p.Children.Add(SettingsControls.Row("URL", path, 100));
                break;
        }

        var iconRow = (StackPanel)WithBrowse(w, icon, "Choose icon",
            [new FilePickerFileType("Icons and images") { Patterns = ["*.ico", "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.exe", "*.dll", "*.icl", "*.cpl", "*.ocx"] }],
            onPicked: picked =>
            {
                // Files holding several icons open the picker right away.
                if (manager.Icons.CountIcons(picked) > 1) w.Push(IconPickerPage.Create(w, dock, item, picked));
            });
        iconRow.Children.Add(SettingsControls.Button("Pick…", () =>
        {
            var file = IconPickerPage.Split(item.IconPath).File;
            if (string.IsNullOrWhiteSpace(file)) file = item.Kind == DockItemKind.Program ? item.Path.Trim('"') : "";
            if (string.IsNullOrWhiteSpace(file)) file = @"%SystemRoot%\System32\shell32.dll";
            w.Push(IconPickerPage.Create(w, dock, item, file));
        }));
        p.Children.Add(SettingsControls.Row("Icon path", iconRow, 100));

        if (Shortcuts.IsShortcut(item.Path))
        {
            var note = new TextBlock { Text = "This item points at a shortcut file.", Opacity = 0.6 };
            p.Children.Add(note);
            p.Children.Add(SettingsControls.Button("Convert to standalone item", () =>
            {
                if (manager.ConvertShortcut(item))
                {
                    Changed();
                    w.Refresh();
                }
                else
                {
                    note.Text = "The shortcut could not be read.";
                }
            }));
        }

        p.Children.Add(SettingsControls.Button("Remove item", () =>
        {
            dock.Items.Remove(item);
            Changed();
            w.Pop();
            w.Refresh();
        }));
        UpdatePreview();
        return p;
    }

    private static readonly string[] KindNames = ["Program", "File or folder", "Link"];

    private static Control WithBrowse(SettingsWindow w, TextBox box, string title, IReadOnlyList<FilePickerFileType>? types, bool folder = false, Action<string>? onPicked = null)
    {
        var browse = SettingsControls.Button("Browse…", () => { });
        browse.Click += async (_, _) =>
        {
            var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = types });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } picked)
            {
                box.Text = picked;
                onPicked?.Invoke(picked);
            }
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, browse } };
        if (folder)
        {
            var pick = SettingsControls.Button("Folder…", () => { });
            pick.Click += async (_, _) =>
            {
                var folders = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose folder" });
                if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } picked) box.Text = picked;
            };
            row.Children.Add(pick);
        }

        return row;
    }
}
