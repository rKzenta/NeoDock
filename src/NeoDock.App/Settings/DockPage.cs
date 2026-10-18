using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>Settings of one dock itself (placement, look, behaviour); its items are on a sub-page.</summary>
internal static class DockPage
{
    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock) =>
        new(() => dock.Name, () => Build(w, dock), () => w.Manager.Config.Docks.Contains(dock), dock);

    private static Control Build(SettingsWindow w, DockConfig dock)
    {
        var changed = () => w.Manager.DockChanged(dock);
        var p = new StackPanel { Spacing = 6 };

        p.Children.Add(SettingsControls.Row("Name", SettingsControls.Text(dock.Name, v =>
        {
            dock.Name = v;
            w.RefreshCrumbs();
            changed();
        }, 320)));

        p.Children.Add(SettingsControls.Heading("Placement"));
        var edge = SettingsControls.Combo("Edge", Enum.GetNames<Edge>(), (int)dock.Edge, i => dock.Edge = (Edge)i, changed);
        var all = w.Screens.All;
        var current = ScreenResolver.Resolve(all, dock);
        var monitor = SettingsControls.Combo("Monitor", all.Select(ScreenResolver.Describe).ToArray(),
            current == null ? -1 : all.ToList().IndexOf(current), i =>
            {
                dock.MonitorIndex = i;
                dock.MonitorDevice = ScreenResolver.DeviceName(all[i]);
            }, changed);
        p.Children.Add(new WrapPanel { Children = { edge, monitor } });
        p.Children.Add(SettingsControls.Slider("Position along edge, %", 0, 100, dock.AlignmentPercent, v => dock.AlignmentPercent = v, changed));

        p.Children.Add(SettingsControls.Heading("Icons"));
        p.Children.Add(SettingsControls.Slider("Icon size", 16, 128, dock.IconSize, v => dock.IconSize = (int)v, changed));
        p.Children.Add(SettingsControls.Slider("Icon opacity", 0, 255, dock.IconAlpha, v => dock.IconAlpha = (byte)v, changed));
        p.Children.Add(SettingsControls.Slider("Spacing", 0, 32, dock.IconSpacing, v => dock.IconSpacing = (int)v, changed));
        p.Children.Add(SettingsControls.Slider("Magnification, %", 100, 200, dock.Magnification * 100, v => dock.Magnification = Math.Round(v) / 100, changed));
        p.Children.Add(SettingsControls.Combo("On launch", Enum.GetNames<ActivationFx>(), (int)dock.ActivationFx, i => dock.ActivationFx = (ActivationFx)i, changed));

        p.Children.Add(SettingsControls.Heading("Behaviour"));
        p.Children.Add(SettingsControls.Slider("Reveal delay, ms", 0, 1000, dock.RevealDelayMs, v => dock.RevealDelayMs = (int)v, changed));
        p.Children.Add(SettingsControls.Check("Reserve screen space", dock.ReserveScreenSpace, v => dock.ReserveScreenSpace = v, changed));
        p.Children.Add(SettingsControls.Check("Stay below windows (raise on edge touch)", dock.AutoHide != AutoHideMode.Never,
            v => dock.AutoHide = v ? AutoHideMode.BelowWindows : AutoHideMode.Never, changed));
        p.Children.Add(SettingsControls.Check("Locked (no drag-to-reorder)", dock.Locked, v => dock.Locked = v, changed));

        p.Children.Add(SettingsControls.Heading("Items"));
        p.Children.Add(SettingsControls.Button($"Items ({dock.Items.Count}) ›", () => w.Push(ItemsPage.Create(w, dock))));
        return p;
    }
}
