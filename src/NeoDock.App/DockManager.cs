using System.Text.Json;
using Avalonia.Media;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App;

/// <summary>
/// Owns the config, the live dock windows and the single settings window, so docks can be
/// added, removed and edited at runtime from anywhere (tray, dock menus, settings pages).
/// </summary>
public sealed class DockManager
{
    private readonly ConfigStore _store;
    private readonly ILauncher _launcher;
    private readonly IShortcutResolver _shortcuts;
    private readonly IScreenReserver _reserver;
    private readonly List<DockWindow> _windows = [];
    private SettingsWindow? _settings;

    public DockManager(AppConfig config, ConfigStore store, IIconProvider icons, ILauncher launcher, IShortcutResolver shortcuts, IScreenReserver reserver, IAutoStart autoStart, IAppCatalog apps, Version currentVersion)
    {
        Config = config;
        Updates = new UpdateManager(this, currentVersion);
        Updates.Changed += () => _settings?.Refresh();
        _store = store;
        Icons = icons;
        _launcher = launcher;
        _shortcuts = shortcuts;
        _reserver = reserver;
        AutoStart = autoStart;
        Apps = apps;
        Loc.Changed += () =>
        {
            foreach (var w in _windows) w.RebuildMenus();
        };
    }

    public AppConfig Config { get; }
    public IIconProvider Icons { get; }
    public IAutoStart AutoStart { get; }
    public IAppCatalog Apps { get; }
    public UpdateManager Updates { get; }
    public IReadOnlyList<DockWindow> Windows => _windows;

    /// <summary>Raised after a dock was added, removed, moved or renamed (the tray menu lists them).</summary>
    public event Action? DocksChanged;

    public void Save() => _store.Save(Config);

    public void Start()
    {
        foreach (var dock in Config.Docks) OpenWindow(dock);
    }

    private DockWindow OpenWindow(DockConfig dock)
    {
        var window = new DockWindow(dock, this, _launcher, _reserver);
        _windows.Add(window);
        return window;
    }

    /// <summary>An edge no dock uses yet, so a new dock is visible and not stacked on another.</summary>
    private Edge? FreeEdge()
    {
        var used = Config.Docks.Select(d => d.Edge).ToHashSet();
        return new[] { Edge.Bottom, Edge.Top, Edge.Left, Edge.Right }.Cast<Edge?>().FirstOrDefault(e => !used.Contains(e!.Value));
    }

    public DockConfig AddDock()
    {
        var edge = FreeEdge() ?? Edge.Bottom;
        var dock = new DockConfig { Name = Loc.S.NewDockNames[(int)edge], Edge = edge };
        Config.Docks.Add(dock);

        var window = OpenWindow(dock);
        if (window.Screens is { Primary: { } primary } screens)
        {
            dock.MonitorIndex = Math.Max(0, screens.All.ToList().IndexOf(primary));
            dock.MonitorDevice = ScreenResolver.DeviceName(primary);
        }

        window.Show();
        Save();
        DocksChanged?.Invoke();
        return dock;
    }

    /// <summary>Copies <paramref name="dock"/> with all its settings and items, right after the original in the list.</summary>
    public DockConfig DuplicateDock(DockConfig dock)
    {
        // Through the source-generated context, so the copy needs no reflection and cannot miss a newly added property.
        var json = JsonSerializer.Serialize(dock, ConfigJsonContext.Default.DockConfig);
        var copy = JsonSerializer.Deserialize(json, ConfigJsonContext.Default.DockConfig)!;
        copy.Name = Loc.S.CopyName(dock.Name);
        if (FreeEdge() is { } edge) copy.Edge = edge;
        Config.Docks.Insert(Config.Docks.IndexOf(dock) + 1, copy);

        OpenWindow(copy).Show();
        Save();
        DocksChanged?.Invoke();
        return copy;
    }

    /// <summary>Moves <paramref name="dock"/> up (-1) or down (+1) in the list; the tray menu follows the same order.</summary>
    public void MoveDock(DockConfig dock, int delta)
    {
        var from = Config.Docks.IndexOf(dock);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= Config.Docks.Count) return;
        Config.Docks.RemoveAt(from);
        Config.Docks.Insert(to, dock);
        Save();
        DocksChanged?.Invoke();
    }

    public void RemoveDock(DockConfig dock)
    {
        var window = _windows.FirstOrDefault(w => w.Config == dock);
        if (window != null)
        {
            _windows.Remove(window);
            window.Close();
        }

        Config.Docks.Remove(dock);
        Save();
        DocksChanged?.Invoke();
    }

    /// <summary>Renames <paramref name="dock"/>, applies and persists it; the tray menu shows the name too.</summary>
    public void RenameDock(DockConfig dock, string name)
    {
        dock.Name = name;
        DockChanged(dock);
        DocksChanged?.Invoke();
    }

    /// <summary>A setting or item of <paramref name="dock"/> was changed in the settings window: apply live and persist.</summary>
    public void DockChanged(DockConfig dock) => _windows.FirstOrDefault(w => w.Config == dock)?.ApplyConfig();

    /// <summary>Shows the locator arrow on <paramref name="dock"/> only (null = none).</summary>
    public void MarkDock(DockConfig? dock)
    {
        foreach (var w in _windows) w.SetMarked(w.Config == dock);
    }

    /// <summary>Briefly shows the locator arrow on <paramref name="dock"/>.</summary>
    public void FlashDock(DockConfig dock) => _windows.FirstOrDefault(w => w.Config == dock)?.Flash();

    /// <summary>Items were changed outside the settings window (dock menu, drag, drop): bring open pages up to date.</summary>
    public void NotifyEdited(DockConfig dock) => _settings?.Refresh();

    /// <summary>Opens (or focuses) the settings window, optionally on a dock, an item or a dock's item list.</summary>
    public void ShowSettings(DockConfig? dock = null, DockItem? item = null, bool itemsPage = false)
    {
        if (_settings == null)
        {
            _settings = new SettingsWindow(this);
            _settings.Closed += (_, _) =>
            {
                _settings = null;
                MarkDock(null);
            };
            _settings.Show();
        }
        else
        {
            _settings.Activate();
        }

        if (dock != null) _settings.GoTo(dock, item, itemsPage);
    }

    /// <summary>Opens the settings window on a named page; used by the <c>--settings</c> command-line switch.</summary>
    public void ShowSettingsPage(string page)
    {
        var dock = Config.Docks.FirstOrDefault();
        switch (page)
        {
            case "items": ShowSettings(dock, null, true); break;
            case "item": ShowSettings(dock, dock?.Items.FirstOrDefault()); break;
            case "apps":
                ShowSettings(dock, null, true);
                if (dock != null) _settings?.Push(Settings.InstalledAppsPage.Create(_settings, dock));
                break;
            case "general" or "about":
                ShowSettings();
                _settings?.ShowPage(page);
                break;
            default: ShowSettings(dock); break;
        }
    }

    public void Shutdown() => (Avalonia.Application.Current?.ApplicationLifetime as
        Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();

    /// <summary>Stores the UI language (null = follow Windows) and switches every open window to it.</summary>
    public void SetLanguage(string? language)
    {
        Config.Language = language;
        Loc.Apply(language);
        Save();
    }

    /// <summary>Stores the settings window theme (null = follow Windows) and switches to it.</summary>
    public void SetTheme(string? theme)
    {
        Config.Theme = theme;
        Themes.Apply(theme);
        Save();
    }

    public void OpenUrl(string url)
    {
        try
        {
            _launcher.OpenUrl(url);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Opening '{url}' failed: {ex.Message}");
        }
    }

    /// <summary>
    /// The file or folder that "Open file location" selects for an item, or null when there is none
    /// (links, packaged apps, <c>shell:</c> names, missing files). A shortcut item points at its target, not at the .lnk.
    /// </summary>
    public string? LocateTarget(DockItem item)
    {
        if (item.Kind is DockItemKind.Link or DockItemKind.App) return null;
        var path = Environment.ExpandEnvironmentVariables(item.Path.Trim().Trim('"'));
        if (string.IsNullOrWhiteSpace(path) || AppNames.IsShellName(path)) return null;

        if (Shortcuts.IsShortcut(path) && File.Exists(path))
        {
            if (_shortcuts.Resolve(path) is { Kind: not DockItemKind.Link } target)
            {
                var inner = Environment.ExpandEnvironmentVariables(target.Path.Trim('"'));
                if (File.Exists(inner) || Directory.Exists(inner)) return inner;
            }

            return path; // the shortcut file itself when it cannot be followed
        }

        if (File.Exists(path) || Directory.Exists(path)) return System.IO.Path.GetFullPath(path);

        // A bare name such as notepad.exe is found the way the shell would: through PATH.
        if (path.IndexOfAny(['\\', '/']) >= 0) return null;
        var names = System.IO.Path.HasExtension(path) ? new[] { path } : new[] { path + ".exe", path };
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in names)
            {
                try
                {
                    var candidate = System.IO.Path.Combine(dir.Trim().Trim('"'), name);
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                    // A malformed PATH entry is skipped.
                }
            }
        }

        return null;
    }

    /// <summary>Opens Explorer with the item's target selected; false when there is nothing to show.</summary>
    public bool RevealTarget(DockItem item) => LocateTarget(item) is { } path && _launcher.Reveal(path);

    public IImage? LoadIcon(DockItem item, int size) => IconImages.Load(Icons, item, size);

    /// <summary>A shortcut becomes a standalone item; anything else is typed by what it is.</summary>
    public DockItem CreateItem(string path)
    {
        if (Shortcuts.IsShortcut(path) && _shortcuts.Resolve(path) is { } resolved) return resolved;

        var isDir = Directory.Exists(path);
        var program = !isDir && Shortcuts.IsExecutable(path);
        return new DockItem
        {
            Kind = program ? DockItemKind.Program : DockItemKind.File,
            Label = isDir ? System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) : System.IO.Path.GetFileNameWithoutExtension(path),
            Path = path,
            WorkingDirectory = program ? System.IO.Path.GetDirectoryName(path) : null,
        };
    }

    /// <summary>Items for dragged shell objects; the ones that turn out to be files are typed like any other file.</summary>
    public List<DockItem> CreateItems(byte[] shellIdList) =>
        _shortcuts.ResolveShellItems(shellIdList)
            .Select(i => i.Kind == DockItemKind.File && System.IO.Path.IsPathFullyQualified(i.Path) ? CreateItem(i.Path) : i)
            .ToList();

    public DockItem CreateItem(InstalledApp app) => new() { Kind = DockItemKind.App, Label = app.Name, Path = app.Path };

    /// <summary>
    /// Replaces a shortcut item's target with the shortcut's contents, in place (settings pages hold the object).
    /// A label or icon the item already has is kept. Returns false, leaving the item untouched, when the shortcut cannot be read.
    /// </summary>
    public bool ConvertShortcut(DockItem item)
    {
        if (!Shortcuts.IsShortcut(item.Path) || _shortcuts.Resolve(item.Path) is not { } resolved) return false;

        item.Kind = resolved.Kind;
        item.Path = resolved.Path;
        item.Arguments = resolved.Arguments;
        item.WorkingDirectory = resolved.WorkingDirectory;
        item.RunAsAdmin = resolved.RunAsAdmin;
        item.RunAsDifferentUser = false;
        if (string.IsNullOrWhiteSpace(item.Label)) item.Label = resolved.Label;
        if (string.IsNullOrWhiteSpace(item.IconPath)) item.IconPath = resolved.IconPath;
        return true;
    }
}
