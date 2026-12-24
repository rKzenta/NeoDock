using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using NeoDock.Core;
using NeoDock.Platform.Windows;

namespace NeoDock.App;

public partial class App : Application
{
    private DockManager? _manager;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            NativeWindow.DisableImeForThread();

            // `--config <path>` lets tests run against a scratch config without touching AppData.
            var args = desktop.Args ?? [];
            var argIndex = Array.IndexOf(args, "--config");
            var customPath = argIndex >= 0 && argIndex + 1 < args.Length ? args[argIndex + 1] : null;
            var configPath = customPath ?? ConfigStore.GetDefaultPath();
            var store = new ConfigStore(configPath);
            var isNew = !File.Exists(configPath);
            var config = store.Load();
            if (AppNames.Repair(config)) store.Save(config);
            Loc.Apply(config.Language);
            Themes.Apply(config.Theme);

            // A fresh install gets one starter dock; later the user can also delete every dock.
            if (isNew && config.Docks.Count == 0)
                config.Docks.Add(new DockConfig { Name = Loc.S.NewDockNames[(int)Edge.Bottom] });

            // `--pretend-version x.y.z` makes the update check compare against another version (testing aid).
            var pretendIndex = Array.IndexOf(args, "--pretend-version");
            var current = typeof(App).Assembly.GetName().Version ?? new Version(1, 0, 0);
            if (pretendIndex >= 0 && pretendIndex + 1 < args.Length && Version.TryParse(args[pretendIndex + 1], out var pretend))
                current = pretend;

            var apps = new ShellAppCatalog();
            _manager = new DockManager(config, store, new Win32IconProvider(), new ShellLauncher(apps), new Win32ShortcutResolver(), new AppBarReserver(), new RegistryAutoStart(), apps, current);
            _manager.Start();
            _manager.Updates.ApplyAutoCheck();
            foreach (var window in _manager.Windows)
                window.Show();

            SetUpTrayIcon(desktop);
            SingleInstance.Listen(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => _manager.ShowSettings()));

            // `--settings [dock|items|item|apps|general|about]` opens the settings window on that page (for testing).
            var settingsIndex = Array.IndexOf(args, "--settings");
            if (settingsIndex >= 0)
                _manager.ShowSettingsPage(settingsIndex + 1 < args.Length ? args[settingsIndex + 1] : "dock");
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetUpTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var tray = new TrayIcon { ToolTipText = "NeoDock" };
        if (AppIcon.Load() is { } icon) tray.Icon = new WindowIcon(icon);
        TrayIcon.SetIcons(this, new TrayIcons { tray });
        BuildTrayMenu(tray);
        _manager!.DocksChanged += () => BuildTrayMenu(tray);
        Loc.Changed += () => BuildTrayMenu(tray);
        _manager.Updates.Changed += () => BuildTrayMenu(tray);
    }

    private void BuildTrayMenu(TrayIcon tray)
    {
        var manager = _manager!;
        var s = Loc.S;
        var menu = new NativeMenu();
        if (manager.Updates.Available is { } update && manager.Updates.State is not UpdateState.UpToDate)
        {
            var upgrade = new NativeMenuItem(s.TrayUpdate(update.Version.ToString(3)));
            upgrade.Click += (_, _) => manager.ShowSettingsPage("about");
            menu.Add(upgrade);
            menu.Add(new NativeMenuItemSeparator());
        }

        var settings = new NativeMenuItem(s.TraySettings);
        settings.Click += (_, _) => manager.ShowSettings();
        menu.Add(settings);
        menu.Add(new NativeMenuItemSeparator());

        foreach (var dock in manager.Config.Docks)
        {
            var d = dock;
            var item = new NativeMenuItem(s.TrayDockSettings(d.Name));
            item.Click += (_, _) => manager.ShowSettings(d);
            menu.Add(item);
        }

        menu.Add(new NativeMenuItemSeparator());
        var exit = new NativeMenuItem(s.MenuExit);
        exit.Click += (_, _) => manager.Shutdown();
        menu.Add(exit);
        tray.Menu = menu;
    }
}
