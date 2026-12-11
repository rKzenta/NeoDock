using Avalonia.Controls;
using Avalonia.Layout;

namespace NeoDock.App.Settings;

/// <summary>Landing page while no dock exists.</summary>
internal static class NoDocksPage
{
    public const string Id = "none";

    public static SettingsWindow.Page Create(SettingsWindow w) =>
        new(() => Loc.S.Docks, () => Build(w), () => true, Id: Id);

    private static Control Build(SettingsWindow w)
    {
        var s = Loc.S;
        var p = new StackPanel();
        p.Children.Add(SettingsControls.EmptyState(Glyphs.Layers, s.NoDocks, s.NoDocksHint));
        var add = SettingsControls.AccentButton(s.AddDock, w.AddDock, Glyphs.Add);
        add.HorizontalAlignment = HorizontalAlignment.Center;
        p.Children.Add(add);
        return p;
    }
}
