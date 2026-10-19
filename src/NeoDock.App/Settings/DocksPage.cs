using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>Root page: every dock with open / remove, plus adding a new dock.</summary>
internal static class DocksPage
{
    public static SettingsWindow.Page Create(SettingsWindow w) => new(() => "Docks", () => Build(w), () => true);

    private static Control Build(SettingsWindow w)
    {
        var manager = w.Manager;
        var screens = w.Screens.All;
        var p = new StackPanel { Spacing = 8 };

        if (manager.Config.Docks.Count == 0)
            p.Children.Add(new TextBlock { Text = "No docks yet.", Opacity = 0.7 });

        foreach (var dock in manager.Config.Docks.ToList())
        {
            var screen = ScreenResolver.Resolve(screens, dock);
            var monitor = screen == null ? "" : $" · monitor {screens.ToList().IndexOf(screen) + 1}";

            var find = SettingsControls.Button("Find", () => manager.FlashDock(dock));
            var open = SettingsControls.Button("Open", () => w.Push(DockPage.Create(w, dock)));
            var remove = new Button { Content = "Remove" };
            var armed = false;
            remove.Click += (_, _) =>
            {
                // No message box in Avalonia: the first click arms the button, the second removes.
                if (!armed)
                {
                    armed = true;
                    remove.Content = "Confirm remove";
                    return;
                }

                manager.RemoveDock(dock);
                w.Refresh();
            };
            remove.LostFocus += (_, _) =>
            {
                armed = false;
                remove.Content = "Remove";
            };

            var info = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = dock.Name, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock { Text = $"{dock.Edge} edge{monitor} · {dock.Items.Count} items", Opacity = 0.7 },
                },
            };
            var row = new DockPanel { LastChildFill = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { find, open, remove } };
            DockPanel.SetDock(buttons, Avalonia.Controls.Dock.Right);
            row.Children.Add(buttons);
            row.Children.Add(info);
            p.Children.Add(new Border { Padding = new Thickness(0, 4), Child = row });
        }

        p.Children.Add(SettingsControls.Button("Add dock", () =>
        {
            var dock = manager.AddDock();
            w.Push(DockPage.Create(w, dock));
        }));

        p.Children.Add(SettingsControls.Heading("General"));
        p.Children.Add(SettingsControls.Check("Start NeoDock with Windows", manager.AutoStart.IsEnabled, manager.AutoStart.SetEnabled, () => { }));
        return p;
    }
}
