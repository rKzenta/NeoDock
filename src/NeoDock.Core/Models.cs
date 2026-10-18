namespace NeoDock.Core;

public enum Edge
{
    Left,
    Top,
    Right,
    Bottom,
}

public enum AutoHideMode
{
    Never,
    /// <summary>Always visible but beneath other windows; raised while the pointer touches the dock's edge.</summary>
    BelowWindows,
}

public enum ActivationFx
{
    None,
    Blink,
    Bounce,
}

public sealed class DockItem
{
    public string Label { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string? IconPath { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? Arguments { get; set; }
    public string? Hotkey { get; set; }
}

public sealed class DockConfig
{
    public string Name { get; set; } = "Dock";

    /// <summary>Stable index into the resolved screen list; re-resolved at runtime.</summary>
    public int MonitorIndex { get; set; }

    /// <summary>GDI device name of the monitor; preferred over <see cref="MonitorIndex"/> when it resolves.</summary>
    public string? MonitorDevice { get; set; }

    public Edge Edge { get; set; } = Edge.Bottom;

    /// <summary>Position of the dock's center along the edge, 0..100.</summary>
    public double AlignmentPercent { get; set; } = 50;

    public int IconSize { get; set; } = 48;

    /// <summary>0..255, mirrors Winstep's DockIconAlpha.</summary>
    public byte IconAlpha { get; set; } = 255;

    public ActivationFx ActivationFx { get; set; } = ActivationFx.Bounce;

    public bool ReserveScreenSpace { get; set; }

    public AutoHideMode AutoHide { get; set; } = AutoHideMode.Never;

    public bool Locked { get; set; }

    public int IconSpacing { get; set; } = 8;

    /// <summary>Scale of the icon under the pointer; 1 disables the hover magnification.</summary>
    public double Magnification { get; set; } = 1.5;

    /// <summary>How long the pointer must rest on the dock's screen edge before it is raised.</summary>
    public int RevealDelayMs { get; set; } = 300;

    public List<DockItem> Items { get; set; } = [];
}

public sealed class AppConfig
{
    public List<DockConfig> Docks { get; set; } = [];
}
