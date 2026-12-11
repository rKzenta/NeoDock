using Avalonia;
using Avalonia.Controls;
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
        p.Children.Add(new SettingsCard(Glyphs.Code, s.ProjectPage, ProjectUrl,
            SettingsControls.TextButton(s.Open, () => w.Manager.OpenUrl(ProjectUrl))));
        return p;
    }
}
