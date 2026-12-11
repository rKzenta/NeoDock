using Avalonia;
using Avalonia.Controls;
using NeoDock.Core;

namespace NeoDock.App.Settings;

/// <summary>Everything about one dock: name, placement, look and behaviour; its items live on a sub-page.</summary>
internal static class DockPage
{
    public static SettingsWindow.Page Create(SettingsWindow w, DockConfig dock) =>
        new(() => dock.Name, () => Build(w, dock), () => w.Manager.Config.Docks.Contains(dock), dock);

    private static Control Build(SettingsWindow w, DockConfig dock)
    {
        var manager = w.Manager;
        var s = Loc.S;
        var screens = w.Screens.All;

        var preview = new PlacementPreview();
        void UpdatePreview()
        {
            var screen = ScreenResolver.Resolve(w.Screens.All, dock);
            var aspect = screen == null ? 16.0 / 9 : (double)screen.Bounds.Width / Math.Max(1, screen.Bounds.Height);
            preview.Update(dock.Edge, dock.AlignmentPercent, aspect, dock.Items.Count);
        }

        void Changed()
        {
            manager.DockChanged(dock);
            UpdatePreview();
        }

        var p = new StackPanel();

        // Name, items and the locator
        var name = SettingsControls.Text(dock.Name, v =>
        {
            dock.Name = v;
            w.RefreshHeader();
            manager.DockChanged(dock);
        }, 260);

        var strip = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4 };
        foreach (var item in dock.Items.Take(6))
            strip.Children.Add(new Image { Width = 24, Height = 24, Source = manager.LoadIcon(item, 24) });
        var itemsCard = new SettingsCard(Glyphs.List, s.Items, s.ItemsCount(dock.Items.Count),
            SettingsControls.Row(strip, SettingsControls.Glyph(Glyphs.Chevron, 12)),
            click: () => w.Push(ItemsPage.Create(w, dock)));

        p.Children.Add(SettingsControls.Group(
            new SettingsCard(Glyphs.Rename, s.DockName, s.DockNameDesc, name),
            itemsCard,
            new SettingsCard(Glyphs.Pin, s.FindOnScreen, s.FindOnScreenDesc, SettingsControls.TextButton(s.Find, () => manager.FlashDock(dock)))));

        // Placement
        p.Children.Add(SettingsControls.Section(s.Placement));
        var previewCard = new Border { Child = preview, Padding = new Thickness(16, 12) };
        previewCard.Classes.Add("card");
        UpdatePreview();

        var edge = new SettingsCard(Glyphs.FullScreen, s.Edge, null, SettingsControls.Segmented(s.EdgeNames, (int)dock.Edge, i =>
        {
            dock.Edge = (Edge)i;
            Changed();
            w.RefreshHeader();
        }));

        var cards = new List<Control>
        {
            previewCard,
            edge,
        };
        if (screens.Count > 1)
        {
            var current = ScreenResolver.Resolve(screens, dock);
            var names = screens.Select((screen, i) => ScreenResolver.Describe(screen, i)).ToArray();
            cards.Add(SettingsControls.ComboCard(Glyphs.Monitor, s.Monitor, null, names,
                current == null ? -1 : screens.ToList().IndexOf(current), i =>
                {
                    dock.MonitorIndex = i;
                    dock.MonitorDevice = ScreenResolver.DeviceName(screens[i]);
                }, Changed));
        }

        cards.Add(SettingsControls.SliderCard(Glyphs.Pin, s.Position, s.PositionDesc, 0, 100, dock.AlignmentPercent, "%",
            v => dock.AlignmentPercent = v, Changed));
        p.Children.Add(SettingsControls.Group([.. cards]));

        // Appearance
        p.Children.Add(SettingsControls.Section(s.Appearance));
        p.Children.Add(SettingsControls.Group(
            SettingsControls.SliderCard(Glyphs.Picture, s.IconSize, null, 16, 128, dock.IconSize, "px", v => dock.IconSize = (int)Math.Round(v), Changed),
            SettingsControls.SliderCard(Glyphs.Color, s.IconOpacity, null, 0, 100, Math.Round(dock.IconAlpha / 2.55), "%",
                v => dock.IconAlpha = (byte)Math.Round(v * 2.55), Changed),
            SettingsControls.SliderCard(Glyphs.List, s.IconSpacing, null, 0, 32, dock.IconSpacing, "px", v => dock.IconSpacing = (int)Math.Round(v), Changed),
            SettingsControls.SliderCard(Glyphs.Zoom, s.Magnification, s.MagnificationDesc, 100, 200, Math.Round(dock.Magnification * 100), "%",
                v => dock.Magnification = Math.Round(v) / 100, Changed),
            SettingsControls.ComboCard(Glyphs.Play, s.LaunchEffect, s.LaunchEffectDesc, s.EffectNames, (int)dock.ActivationFx,
                i => dock.ActivationFx = (ActivationFx)i, Changed)));

        // Behaviour: the reveal delay only matters below windows, the reservation only while floating on top.
        p.Children.Add(SettingsControls.Section(s.Behaviour));
        var below = dock.AutoHide != AutoHideMode.Never;
        SettingsCard? reveal = null, reserve = null;
        var stayBelow = SettingsControls.ToggleCard(Glyphs.Layers, s.StayBelow, s.StayBelowDesc, below, v =>
        {
            dock.AutoHide = v ? AutoHideMode.BelowWindows : AutoHideMode.Never;
            if (reveal != null) reveal.IsEnabled = v;
            if (reserve != null) reserve.IsEnabled = !v;
        }, Changed);
        reveal = SettingsControls.SliderCard(Glyphs.Clock, s.RevealDelay, s.RevealDelayDesc, 0, 1000, dock.RevealDelayMs, s.UnitMs,
            v => dock.RevealDelayMs = (int)Math.Round(v), Changed);
        reveal.IsEnabled = below;
        reserve = SettingsControls.ToggleCard(Glyphs.FullScreen, s.ReserveSpace, s.ReserveSpaceDesc, dock.ReserveScreenSpace,
            v => dock.ReserveScreenSpace = v, Changed);
        reserve.IsEnabled = !below;
        p.Children.Add(SettingsControls.Group(
            stayBelow,
            reveal,
            reserve,
            SettingsControls.ToggleCard(Glyphs.Lock, s.LockDock, s.LockDockDesc, dock.Locked, v => dock.Locked = v, Changed)));

        // Removing a dock is last and asks first.
        var remove = new SettingsCard(Glyphs.Delete, s.RemoveDock, s.RemoveDockDesc,
            SettingsControls.ConfirmButton(s.Remove, s.RemoveDockQuestion, s.RemoveDockDetail, s.Remove, () =>
            {
                manager.RemoveDock(dock);
                w.Refresh();
            }));
        remove.Margin = new Thickness(0, 28, 0, 0);
        p.Children.Add(remove);
        return p;
    }
}
