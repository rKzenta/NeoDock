using Avalonia.Controls;
using Avalonia.Threading;

namespace NeoDock.App.Settings;

/// <summary>Application-wide settings: autostart, updates, the UI language and the theme.</summary>
internal static class GeneralPage
{
    public const string Id = "general";

    public static SettingsWindow.Page Create(SettingsWindow w) =>
        new(() => Loc.S.General, () => Build(w), () => true, Id: Id);

    private static Control Build(SettingsWindow w)
    {
        var manager = w.Manager;
        var s = Loc.S;
        var p = new StackPanel();
        p.Children.Add(SettingsControls.Group(
            SettingsControls.ToggleCard(Glyphs.Power, s.Startup, s.StartupDesc, manager.AutoStart.IsEnabled, manager.AutoStart.SetEnabled, () => { }),
            SettingsControls.ToggleCard(Glyphs.Sync, s.AutoUpdate, s.AutoUpdateDesc, manager.Config.CheckForUpdates, on =>
            {
                manager.Config.CheckForUpdates = on;
                manager.Save();
                manager.Updates.ApplyAutoCheck();
            }, () => { }),
            SettingsControls.ComboCard(Glyphs.Globe, s.Language, s.LanguageDesc, s.LanguageNames, Loc.IndexOf(manager.Config.Language),
                // Switching rebuilds every window, including the combo that raised this event, so let the event finish first.
                i => Dispatcher.UIThread.Post(() => manager.SetLanguage(Loc.FromIndex(i))), () => { }),
            SettingsControls.ComboCard(Glyphs.Color, s.Theme, s.ThemeDesc, s.ThemeNames, Themes.IndexOf(manager.Config.Theme),
                i => Dispatcher.UIThread.Post(() => manager.SetTheme(Themes.FromIndex(i))), () => { })));
        return p;
    }
}
