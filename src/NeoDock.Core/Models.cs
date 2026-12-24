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

/// <summary>What a dock item opens. <see cref="Program"/> is 0 so items saved before kinds existed keep launching as before.</summary>
public enum DockItemKind
{
    /// <summary>An executable started with arguments and a working directory.</summary>
    Program,
    /// <summary>A file or folder opened by the shell with its default program.</summary>
    File,
    /// <summary>A URL opened by the registered protocol handler.</summary>
    Link,
    /// <summary>A packaged (MSIX/UWP/Store) app, identified by its AppUserModelID rather than a file path.</summary>
    App,
}

public sealed class DockItem
{
    public DockItemKind Kind { get; set; }
    public string Label { get; set; } = string.Empty;
    /// <summary>
    /// Program path, file/folder path (or <c>shell:</c> name), URL or <c>shell:AppsFolder\</c> name of a packaged app,
    /// depending on <see cref="Kind"/>.
    /// </summary>
    public string Path { get; set; } = string.Empty;
    public bool RunAsAdmin { get; set; }
    /// <summary>Start under another account; Windows asks for it every time. Mutually exclusive with <see cref="RunAsAdmin"/>.</summary>
    public bool RunAsDifferentUser { get; set; }
    public string? IconPath { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? Arguments { get; set; }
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

    /// <summary>0..255 icon opacity.</summary>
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
    /// <summary>UI language: <c>"en"</c>, <c>"ru"</c>, or null to follow the Windows display language.</summary>
    public string? Language { get; set; }

    /// <summary>Settings window theme: <c>"light"</c>, <c>"dark"</c>, <c>"neon"</c>, or null to follow the Windows app mode.</summary>
    public string? Theme { get; set; }

    /// <summary>Look for a new release on GitHub at start and then once a day.</summary>
    public bool CheckForUpdates { get; set; } = true;

    public List<DockConfig> Docks { get; set; } = [];
}
