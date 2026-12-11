using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace NeoDock.App.Settings;

/// <summary>Name, version and a link to the project.</summary>
internal static class AboutPage
{
    public const string Id = "about";
    private const string ProjectUrl = "https://github.com/rKzenta/NeoDock";

    public static SettingsWindow.Page Create(SettingsWindow w) =>
        new(() => Loc.S.About, () => Build(w), () => true, Id: Id);

    private static Control Build(SettingsWindow w)
    {
        var s = Loc.S;
        var version = typeof(App).Assembly.GetName().Version!.ToString(3);

        var title = new TextBlock { Text = "NeoDock", FontSize = 24, FontWeight = FontWeight.SemiBold };
        var line = new TextBlock { Text = s.VersionLabel(version) };
        line.Classes.Add("secondary");
        var about = new TextBlock { Text = s.AboutText };
        var hero = new Border { Padding = new Thickness(24, 20) };
        hero.Classes.Add("card");
        hero.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 20,
            Children =
            {
                new Image { Width = 72, Height = 72, Source = AppIcon.Load() },
                new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Children = { title, line, about } },
            },
        };

        var p = new StackPanel { Spacing = 8 };
        p.Children.Add(hero);
        p.Children.Add(UpdateCard(w.Manager));
        p.Children.Add(new SettingsCard(Glyphs.Code, s.ProjectPage, ProjectUrl,
            SettingsControls.TextButton(s.Open, () => w.Manager.OpenUrl(ProjectUrl))));
        return p;
    }

    /// <summary>Update status and the actions that fit it; the window re-renders on every <see cref="UpdateManager.Changed"/>.</summary>
    private static Control UpdateCard(DockManager manager)
    {
        var s = Loc.S;
        var updates = manager.Updates;
        var latest = updates.Available?.Version.ToString(3) ?? "";

        var check = SettingsControls.TextButton(s.CheckNow, () => _ = updates.CheckAsync(true));
        Control action = check;
        string? description = null;

        switch (updates.State)
        {
            case UpdateState.Checking:
                description = s.Checking;
                check.IsEnabled = false;
                break;
            case UpdateState.UpToDate:
                description = s.UpToDate(updates.Current.ToString(3));
                break;
            case UpdateState.Failed:
                description = s.UpdateFailed(updates.Error ?? "");
                break;
            case UpdateState.Available:
                description = s.UpdateAvailable(latest);
                action = SettingsControls.Row(
                    SettingsControls.TextButton(s.WhatsNew, () => manager.OpenUrl(updates.Available!.ReleasePageUrl)),
                    InstallButton(manager, latest));
                break;
            case UpdateState.Downloading:
                description = s.Downloading((int)(updates.Progress * 100));
                action = SettingsControls.Row();
                break;
        }

        var card = new SettingsCard(Glyphs.Sync, s.Updates, description, action);
        if (updates.State != UpdateState.Downloading) return card;

        return new StackPanel
        {
            Spacing = 2,
            Children = { card, new ProgressBar { Minimum = 0, Maximum = 1, Value = updates.Progress, Margin = new Thickness(0, 2, 0, 0) } },
        };
    }

    /// <summary>"Download and install" asks once in a flyout, because the app closes right after the download.</summary>
    private static Button InstallButton(DockManager manager, string version)
    {
        var s = Loc.S;
        var button = SettingsControls.AccentButton(s.DownloadInstall, () => { }, Glyphs.Download);
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        flyout.Content = new StackPanel
        {
            Spacing = 12,
            MaxWidth = 300,
            Children =
            {
                new TextBlock { Text = s.UpdateConfirm(version), TextWrapping = TextWrapping.Wrap },
                SettingsControls.AccentButton(s.Install, () =>
                {
                    flyout.Hide();
                    _ = manager.Updates.InstallAsync();
                }),
            },
        };
        button.Flyout = flyout;
        return button;
    }
}
