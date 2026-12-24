# Architecture

NeoDock is a C# / [Avalonia](https://avaloniaui.net/) application for Windows, compiled ahead of time with NativeAOT.

## Projects

| Project | Target | Contents |
| --- | --- | --- |
| `src/NeoDock.Core` | `net10.0` | Config model (`AppConfig`, `DockConfig`, `DockItem`), source-generated JSON store (`ConfigStore`, `ConfigJsonContext`), platform interfaces (`IIconProvider`, `ILauncher`, `IShortcutResolver`, `IAppCatalog`, `IScreenReserver`, `IAutoStart`), the names of packaged apps (`AppNames`), the GitHub update source. |
| `src/NeoDock.Platform.Windows` | `net10.0-windows` | Win32 implementations: icon extraction (`PrivateExtractIconsW`, shell image lists, `IShellItemImageFactory` for `shell:` names), the packaged-app list (`shell:AppsFolder`), shell launching and *Open file location*, `.lnk` / `.url` and dragged shell ID list reading, AppBar reservation, autostart, window styles and z-order (`NativeWindow`). |
| `src/NeoDock.App` | `net10.0-windows` | Avalonia UI, published as `NeoDock.exe`. |
| `installer/NeoDock.Installer` | WiX 5 | Per-user MSI. |

## Main components

- **`DockManager`** owns the config, one `DockWindow` per dock, the single settings window and the `UpdateManager`.
  Everything that adds, removes or edits docks (tray, dock menus, settings pages) goes through it.
- **`DockWindow`** is a borderless, transparent, non-activating window on one screen edge. It lays out the icons, runs the hover
  magnification and the drag / drop gap animations on display frames, and in *below windows* mode polls the cursor to raise
  the dock when the pointer rests on the screen edge.
- **`SettingsWindow`** is a sidebar (docks, *General*, *About*) over a stack of pages with a breadcrumb. Each dock entry has a
  right-click menu (`DockMenu`) backed by `DockManager.DuplicateDock` / `MoveDock` / `RemoveDock`.
  The pages in `Settings/` are built in code from `SettingsCard` / `SettingsControls`; they hold model objects, so a change made on
  the dock itself (menu, drag, drop) refreshes the open pages.
- **Packaged apps** are items of kind `App` whose path is `shell:AppsFolder\<AppUserModelID>`. They have no file path, so
  a drag from `shell:AppsFolder` carries only a `Shell IDList Array`, which `IShortcutResolver.ResolveShellItems` turns into
  items when a drop has no files. The *Installed apps* page (`Settings/InstalledAppsPage.cs`) lists them through
  `IAppCatalog` and loads their icons on a background thread. An app with arguments is started through
  `IApplicationActivationManager`, otherwise by the shell.
- **`DockMarker`** is a separate click-through overlay window that points at the dock being edited.
- **`UpdateManager`** checks GitHub Releases and installs a newer MSI after the user confirmed.
- **Localization**: every user-visible text comes from `Strings` (`Strings.En.cs`, `Strings.Ru.cs`) through `Loc.S`.
  Members are `required`, so a new text does not build until both languages provide it.

## NativeAOT rules

- No runtime reflection. JSON goes through source-generated contexts; every serialized type is registered in one.
- Compiled bindings only.
- Win32 calls use source-generated `[LibraryImport]`; COM interfaces (`IShellLinkW`, `IShellItem`, image lists) are called by
  vtable slot instead of reflection-based COM interop. Interop structs stay blittable.
- The publish must stay free of trim and AOT warnings.

## Configuration

Settings are stored in `%AppData%\NeoDock\config.json`: the UI language, the update-check switch and the list of docks,
each with its placement (monitor device name, edge, position along the edge), appearance, behaviour and items.
A dock finds its monitor by GDI device name and falls back to the monitor index when that display is gone.

## Known limitations

- Bare program names such as `calc.exe` launch through `PATH` but get no icon.
- An advertised MSI shortcut whose key path is a data file (for example some WSL Start-menu entries) resolves to that file.
- The IME is disabled on the UI thread (needed to keep topmost z-order working), so CJK input methods do not work in text fields.
- *Run as a different user* is not offered for packaged apps, `.ps1`, `.com`, shortcuts or bare names without an
  extension. It needs the Secondary Logon service and an account with a password. The other account must have access to
  the program and the working folder, and does not see your mapped network drives.
  `%VARS%` in the item are expanded with the environment of the account running the dock, not the chosen one.
