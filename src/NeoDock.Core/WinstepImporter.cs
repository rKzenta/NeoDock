using System.Runtime.Versioning;
using Microsoft.Win32;

namespace NeoDock.Core;

/// <summary>A dock imported from Winstep, paired with its raw virtual-desktop position so the
/// caller (which knows actual screen geometry) can resolve it to a monitor/alignment.</summary>
public sealed record ImportedDock(DockConfig Dock, int PosX, int PosY);

/// <summary>
/// One-time importer that reads an existing Winstep NeXuS dock configuration from
/// HKCU\Software\WinSTEP2000\WorkSHELF\Docks and converts the Type-1 (launcher) docks/items
/// into <see cref="DockConfig"/>s. Winstep-specific concepts with no equivalent here
/// (backgrounds, magnification, applet modules, internal commands) are intentionally dropped.
/// </summary>
[SupportedOSPlatform("windows")]
public static class WinstepImporter
{
    private const string RegistryPath = @"Software\WinSTEP2000\WorkSHELF\Docks";
    private const int LauncherItemType = 1;

    /// <summary>
    /// Reads the live Winstep dock configuration for the current user, if present.
    /// Returns null when the key doesn't exist (Winstep not installed/configured).
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static IReadOnlyList<ImportedDock>? TryImport()
    {
        using var docksKey = Registry.CurrentUser.OpenSubKey(RegistryPath);
        if (docksKey is null)
        {
            return null;
        }

        var dockCount = ReadInt(docksKey, "NoDocks") ?? 0;
        var result = new List<ImportedDock>();

        for (var dockIndex = 1; dockIndex <= dockCount; dockIndex++)
        {
            var imported = ImportDock(docksKey, dockIndex);
            if (imported is not null)
            {
                result.Add(imported);
            }
        }

        return result;
    }

    private static ImportedDock? ImportDock(RegistryKey docksKey, int dockIndex)
    {
        var name = ReadString(docksKey, $"DockName{dockIndex}");
        if (name is null)
        {
            // Not every 1..NoDocks slot is guaranteed populated; skip gaps.
            return null;
        }

        var posX = ReadInt(docksKey, $"DockPosX{dockIndex}") ?? 0;
        var posY = ReadInt(docksKey, $"DockPosY{dockIndex}") ?? 0;
        var orientation = ReadInt(docksKey, $"DockOrientation{dockIndex}") ?? 0;
        var alignment = ReadInt(docksKey, $"DockAlignment{dockIndex}") ?? 50;
        var iconSize = ReadInt(docksKey, $"DockIconSize{dockIndex}") ?? 48;
        var iconAlpha = ReadInt(docksKey, $"DockIconAlpha{dockIndex}") ?? 255;
        var bounce = ReadBool(docksKey, $"DockIconBounce{dockIndex}");
        var attentionFx = ReadBool(docksKey, $"DockAttentionFx{dockIndex}");
        var locked = ReadBool(docksKey, $"DockLocked{dockIndex}");
        var spacing = ReadInt(docksKey, $"DockIconSpacing{dockIndex}") ?? 8;

        var dock = new DockConfig
        {
            Name = $"{MapOrientation(orientation)} dock",
            // Resolved to an actual monitor/alignment by the caller via PosX/PosY below,
            // since screen geometry isn't known at import time.
            MonitorIndex = 0,
            Edge = MapOrientation(orientation),
            AlignmentPercent = Math.Clamp(alignment, 0, 100),
            IconSize = iconSize,
            IconAlpha = (byte)Math.Clamp(iconAlpha, 0, 255),
            ActivationFx = bounce ? ActivationFx.Bounce : attentionFx ? ActivationFx.Blink : ActivationFx.None,
            // Docks float over the desktop instead of shifting other windows; Winstep's flag is ignored.
            ReserveScreenSpace = false,
            AutoHide = AutoHideMode.BelowWindows,
            Locked = locked,
            IconSpacing = spacing,
        };

        dock.Items.AddRange(ImportItems(docksKey, dockIndex));

        return new ImportedDock(dock, posX, posY);
    }

    private static IEnumerable<DockItem> ImportItems(RegistryKey docksKey, int dockIndex)
    {
        var itemCount = ReadInt(docksKey, $"DockNoItems{dockIndex}") ?? 0;

        for (var itemIndex = 0; itemIndex < itemCount; itemIndex++)
        {
            var prefix = $"{dockIndex}";
            var type = ReadInt(docksKey, $"{prefix}Type{itemIndex}") ?? 0;
            if (type != LauncherItemType)
            {
                continue; // internal commands (2) and applet modules (3) are out of scope
            }

            var label = ReadString(docksKey, $"{prefix}Label{itemIndex}");
            var path = ReadString(docksKey, $"{prefix}Path{itemIndex}");
            if (label is null || path is null)
            {
                continue;
            }

            yield return new DockItem
            {
                Label = label,
                Path = path,
                IconPath = ReadString(docksKey, $"{prefix}IconPath{itemIndex}") is { Length: > 0 } icon ? icon : null,
                WorkingDirectory = ReadString(docksKey, $"{prefix}StartPath{itemIndex}") is { Length: > 0 } wd ? wd : null,
                Arguments = ReadString(docksKey, $"{prefix}Arg{itemIndex}") is { Length: > 0 } args ? args : null,
                Hotkey = ReadString(docksKey, $"{prefix}Hotkey{itemIndex}") is { Length: > 0 } hk ? hk : null,
            };
        }
    }

    /// <summary>
    /// Winstep orientation: 0=left, 1=right, 2=top, 3=bottom (confirmed from the live registry
    /// export: orientation 3 on a dock whose DockPosY sits near the bottom of its monitor).
    /// </summary>
    private static Edge MapOrientation(int orientation) => orientation switch
    {
        0 => Edge.Left,
        1 => Edge.Right,
        2 => Edge.Top,
        3 => Edge.Bottom,
        _ => Edge.Bottom,
    };

    [SupportedOSPlatform("windows")]
    private static string? ReadString(RegistryKey key, string name) => key.GetValue(name) as string;

    [SupportedOSPlatform("windows")]
    private static int? ReadInt(RegistryKey key, string name)
    {
        var raw = key.GetValue(name) as string;
        return raw is not null && int.TryParse(raw, out var value) ? value : null;
    }

    [SupportedOSPlatform("windows")]
    private static bool ReadBool(RegistryKey key, string name) =>
        string.Equals(key.GetValue(name) as string, "True", StringComparison.OrdinalIgnoreCase);
}
