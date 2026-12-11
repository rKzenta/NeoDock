using Avalonia.Platform;
using NeoDock.Core;
using NeoDock.Platform.Windows;

namespace NeoDock.App;

/// <summary>Maps a dock's stored monitor identity onto the current screen list.</summary>
public static class ScreenResolver
{
    public static string? DeviceName(Screen screen) =>
        screen.TryGetPlatformHandle() is { Handle: var h } && h != 0 ? NativeWindow.GetMonitorDeviceName(h) : null;

    /// <summary>Device name first, then the stored index, then the primary screen.</summary>
    public static Screen? Resolve(IReadOnlyList<Screen> screens, DockConfig config)
    {
        if (screens.Count == 0) return null;

        if (!string.IsNullOrEmpty(config.MonitorDevice))
        {
            foreach (var s in screens)
            {
                if (string.Equals(DeviceName(s), config.MonitorDevice, StringComparison.OrdinalIgnoreCase)) return s;
            }
        }

        return screens[Math.Clamp(config.MonitorIndex, 0, screens.Count - 1)];
    }

    public static string Describe(Screen screen, int index)
    {
        var name = DeviceName(screen)?.TrimStart('\\', '.') ?? "?";
        return $"{index + 1}: {name} {screen.Bounds.Width}×{screen.Bounds.Height}{(screen.IsPrimary ? $" ({Loc.S.Primary})" : "")}";
    }
}
