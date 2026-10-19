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

            // A fresh install gets one starter dock; later the user can also delete every dock.
            if (isNew && config.Docks.Count == 0)
                config.Docks.Add(new DockConfig { Name = "Bottom dock" });

            _manager = new DockManager(config, store, new Win32IconProvider(), new ShellLauncher(), new Win32ShortcutResolver(), new AppBarReserver(), new RegistryAutoStart());
            _manager.Start();
            foreach (var window in _manager.Windows)
                window.Show();

            SetUpTrayIcon(desktop);
            SingleInstance.Listen(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => _manager.ShowSettings()));
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetUpTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var tray = new TrayIcon { ToolTipText = "NeoDock", Icon = new WindowIcon(MakeTrayBitmap()) };
        TrayIcon.SetIcons(this, new TrayIcons { tray });
        BuildTrayMenu(tray);
        _manager!.DocksChanged += () => BuildTrayMenu(tray);
    }

    private void BuildTrayMenu(TrayIcon tray)
    {
        var manager = _manager!;
        var menu = new NativeMenu();
        var settings = new NativeMenuItem("Settings…");
        settings.Click += (_, _) => manager.ShowSettings();
        menu.Add(settings);
        menu.Add(new NativeMenuItemSeparator());

        foreach (var dock in manager.Config.Docks)
        {
            var d = dock;
            var item = new NativeMenuItem($"{d.Name} settings…");
            item.Click += (_, _) => manager.ShowSettings(d);
            menu.Add(item);
        }

        menu.Add(new NativeMenuItemSeparator());
        var exit = new NativeMenuItem("Exit NeoDock");
        exit.Click += (_, _) => manager.Shutdown();
        menu.Add(exit);
        tray.Menu = menu;
    }

    /// <summary>Simple generated glyph (rounded dock bar with three dots) so no asset is needed.</summary>
    private static Avalonia.Media.Imaging.WriteableBitmap MakeTrayBitmap()
    {
        const int size = 32;
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(size, size), new Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Unpremul);
        using var fb = bmp.Lock();
        var px = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var bar = y is >= 18 and < 28 && x is >= 3 and < 29;
                var dot = y is >= 8 and < 14 && (x is >= 5 and < 11 || x is >= 13 and < 19 || x is >= 21 and < 27);
                var i = (y * size + x) * 4;
                if (bar) { px[i] = 0x60; px[i + 1] = 0x60; px[i + 2] = 0x60; px[i + 3] = 0xFF; }
                else if (dot) { px[i] = 0xF0; px[i + 1] = 0xA0; px[i + 2] = 0x40; px[i + 3] = 0xFF; }
            }
        }

        System.Runtime.InteropServices.Marshal.Copy(px, 0, fb.Address, px.Length);
        return bmp;
    }
}
