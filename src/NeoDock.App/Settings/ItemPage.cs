using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using NeoDock.Core;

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

        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(SettingsControls.Row("Icon", preview, 100));
        p.Children.Add(SettingsControls.Row("Label", label, 100));
        p.Children.Add(SettingsControls.Row("Path", WithBrowse(w, path, "Choose program or file", null), 100));
        p.Children.Add(SettingsControls.Row("Arguments", args, 100));
        p.Children.Add(SettingsControls.Row("Working dir", workDir, 100));
        p.Children.Add(SettingsControls.Row("Icon path", WithBrowse(w, icon, "Choose icon",
            [new FilePickerFileType("Icons and images") { Patterns = ["*.ico", "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.exe", "*.dll"] }]), 100));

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

    private static Control WithBrowse(SettingsWindow w, TextBox box, string title, IReadOnlyList<FilePickerFileType>? types)
    {
        var browse = SettingsControls.Button("Browse…", () => { });
        browse.Click += async (_, _) =>
        {
            var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, FileTypeFilter = types });
            if (files.Count > 0 && files[0].TryGetLocalPath() is { } picked) box.Text = picked;
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, browse } };
    }
}
