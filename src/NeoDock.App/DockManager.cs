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
    private readonly IScreenReserver _reserver;
    private readonly List<DockWindow> _windows = [];
    private SettingsWindow? _settings;

    public DockManager(AppConfig config, ConfigStore store, IIconProvider icons, ILauncher launcher, IScreenReserver reserver)
    {
        Config = config;
        _store = store;
        Icons = icons;
        _launcher = launcher;
        _reserver = reserver;
    }

    public AppConfig Config { get; }
    public IIconProvider Icons { get; }
    public IReadOnlyList<DockWindow> Windows => _windows;

    /// <summary>Raised after a dock was added or removed (the tray menu lists them).</summary>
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

    public DockConfig AddDock()
    {
        // Prefer an edge no dock uses yet so the new dock is visible and not stacked on another.
        var used = Config.Docks.Select(d => d.Edge).ToHashSet();
        var edge = new[] { Edge.Bottom, Edge.Top, Edge.Left, Edge.Right }.Cast<Edge?>().FirstOrDefault(e => !used.Contains(e!.Value)) ?? Edge.Bottom;
        var dock = new DockConfig { Name = $"{edge} dock", Edge = edge };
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

    public void Shutdown() => (Avalonia.Application.Current?.ApplicationLifetime as
        Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();

    public IImage? LoadIcon(DockItem item, int size) => IconImages.Load(Icons, item, size);

    public static DockItem CreateItem(string path)
    {
        var isDir = Directory.Exists(path);
        return new DockItem
        {
            Label = isDir ? System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) : System.IO.Path.GetFileNameWithoutExtension(path),
            Path = path,
            WorkingDirectory = isDir ? null : System.IO.Path.GetDirectoryName(path),
        };
    }
}
