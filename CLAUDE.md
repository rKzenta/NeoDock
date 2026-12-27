# CLAUDE.md

NeoDock: a Windows-only dock launcher in C# / Avalonia, published as NativeAOT. User docs: `README.md`; developer docs:
`docs/building.md`, `docs/architecture.md`; history: `CHANGELOG.md`.

Scope decided with the user: docks with launcher items only, JSON config in AppData, Windows-only `win-x64`. Out of scope unless
asked again: hotkeys (dropped), tabs, skins/backgrounds/reflections, internal commands, applets, other platforms.

## Conventions

- All code comments, documentation, commit messages and these files are written in **English**.
- Match the surrounding code style; keep comments sparse and explain *why*, not *what*.
- After each completed change keep this file, the *Unreleased* section of `CHANGELOG.md` and `docs/` current.
- After a visible UI change, regenerate the screenshots with `pwsh docs/images/capture.ps1` (publish the AOT exe first). It captures
  every theme into `docs/images/<theme>/` on a matching desktop background (neon: `wallpaper-neon.png`), runs a demo config and
  restores the wallpaper afterwards. The README uses `docs/images/neon/`. Look at every image before committing.

## Layout

- `src/NeoDock.Core` — platform-agnostic models, JSON config, interfaces.
- `src/NeoDock.Platform.Windows` — Win32 implementations of the Core interfaces.
- `src/NeoDock.App` — Avalonia UI (WinExe, NativeAOT): `DockManager` (docks, config, settings window), `DockWindow` (one per dock), `SettingsWindow` (sidebar + breadcrumb page stack) + `Settings/` pages with the `SettingsControls` / `SettingsCard` building blocks, `Localization/` (`Strings`, `Loc`), `IconImages`, `AppIcon`.
- `site/` — the project website (Vite + React + TS + Tailwind), served at https://rkzenta.github.io/NeoDock/; see "Website" below.
- `tools/icon/neodock_icon.py` generates `Assets/NeoDock.ico` and `docs/images/icon.png`; `tools/readme/neodock_banner.py` generates `docs/images/banner.svg` (see `docs/building.md`).

## Build and publish

- Debug build: `dotnet build NeoDock.slnx`
- NativeAOT publish needs the MSVC environment. From PowerShell, in the repo root, run:
  `cmd.exe /c .\publish-aot.bat`
  (Git Bash mangles `cmd /c`; the "vswhere.exe is not recognized" line from `vcvars64` is harmless.)
- Output: `src/NeoDock.App/bin/x64/Release/net10.0-windows/win-x64/publish/NeoDock.exe`.

## AOT rules

- No runtime reflection. JSON goes through the source-generated `ConfigJsonContext`
  (register every serialized type there).
- Use compiled bindings (`AvaloniaUseCompiledBindingsByDefault`); set `x:DataType` in XAML.
- Win32 via source-generated `[LibraryImport]` (partial methods), never `[DllImport]`; no reflection-based COM.
  Keep interop structs blittable: use `ushort` instead of `char` in struct fields, `[return: MarshalAs(UnmanagedType.Bool)]` on BOOL returns.
- The publish must stay free of trim/AOT warnings.

## Config

- `NeoDock.exe --config <path>` (also skips the single-instance guard) uses a scratch config file for testing.
- `NeoDock.exe --settings [dock|items|item|apps|general|about]` opens the settings window on that page at startup (testing aid, handy for screenshots).
  Do not put a screenshot of `apps` (*Installed apps*) into the repo: it shows the user's own app list.
- Docks identify their monitor by GDI device name (`MonitorDevice`), falling back to `MonitorIndex`.

- Stored at `%AppData%\NeoDock\config.json` (`ConfigStore`).

## Environment

- .NET SDK 10, Avalonia 12.1.4, Visual Studio 2026 Community (for the native linker).

## Gotchas

- AppBar reservation: reserve only after the window size is stable (first layout passes report bogus
  bounds), place windows with `NativeWindow.Move` rather than Avalonia `Position`, and re-assert the
  position after the shell has processed all reservations.
- The dev machine's display alternates between 1920x1080 and 1280x720 depending on the session;
  screenshots/rects must be taken in the same state.
- PowerShell tool calls do not share `Add-Type` types; put helpers in a script file.
- Below-windows mode (`AutoHideMode.BelowWindows`): the covered dock gets no pointer events, so the edge
  touch is detected by polling `NativeWindow.TryGetCursor`; z-order is changed with `NativeWindow.Raise`/`Lower`.
- Below-windows trigger strip is built from the monitor bounds; the dock itself is placed in the work area.
- Fullscreen games hide the cursor but keep it moving along the screen edge, so the strip would fire. `NativeWindow.IsFullscreenAppOn`
  (foreground window covers the monitor, is not zoomed/ours/desktop) suppresses the reveal on that monitor.
- Avalonia parents every window to one hidden owner, and owned windows change z-order together, so all docks
  rose at once; `NativeWindow.MakeDockWindow` drops the owner (`GWLP_HWNDPARENT = 0`) and sets `WS_EX_TOOLWINDOW`.
- A window that gets activated (a dock, or the context-menu popup owned by it) becomes owner of a "Default IME"
  window, after which `SetWindowPos(HWND_TOPMOST)` returns success but silently does nothing: that dock never
  reappears (showed up as "right dock stops working", and after closing its menu). `App` calls
  `NativeWindow.DisableImeForThread()` before any window exists; only CJK IME input is lost.
- Dock windows are `WS_EX_NOACTIVATE` so Windows never raises them on its own; `PollCursor` also reconciles `_raised`
  with the real `WS_EX_TOPMOST`. `Lower` must use `HWND_BOTTOM` alone (going through `HWND_NOTOPMOST` flashes the dock).
- Shell jumbo (256 px) image list draws small icons into the top-left corner; `FromShell` detects that and falls back to the 48 px list.
- Animate with `RequestAnimationFrame` and time-based easing, not `DispatcherTimer` (uneven ~15.6 ms ticks look jerky).
- Settings are one `SettingsWindow` with a page stack (`SettingsWindow.Page` = title, builder, validity); pages hold model objects, not indices. Changes made in the window go through `DockManager.DockChanged`; changes made on the dock itself (menu, drag, drop) call `DockWindow.OnItemsEdited`, which also refreshes the open settings pages.
- The sidebar dock entries have a context menu (`SettingsWindow.DockMenu`). `DockManager.DuplicateDock` clones a dock through
  `ConfigJsonContext.Default.DockConfig` (that is why `DockConfig` is registered there), so new `DockConfig` properties are copied automatically.
  "Remove" opens `SettingsControls.ConfirmFlyout` posted to the dispatcher, because a flyout shown while the menu closes is dismissed with it.
- Icon shifts (live reorder and the drop gap) are `ItemView.Shift/ShiftTarget`, eased in `StepMagnification`; `AlongRoom` reserves half a slot of transparent window padding for them.
- The locator arrow (`DockMarker`) is a separate click-through overlay window (`NativeWindow.MakeOverlayWindow`), so the dock's size and reservation stay untouched. `SettingsWindow.Render` marks the dock of the top page (`Page.Dock`); a marked below-windows dock is kept raised.
- The tray menu holds copies of its texts, and Avalonia on Windows never raises `NativeMenu.NeedsUpdate`/`Opening` for it, so it
  cannot be filled on open. Whatever changes data shown there must raise an event `App.SetUpTrayIcon` listens to; rename docks
  through `DockManager.RenameDock` (raises `DocksChanged`).
- `python` is only the Store stub on this machine; do scripted edits with the Edit tool or sed.
- Item kinds: `DockItemKind.Program` is 0 on purpose (items saved before kinds existed deserialize as Program and still launch through a `.lnk`/`.url` path). Shortcuts are turned into standalone items only on drop/add (`DockManager.CreateItem`) or by the manual Convert buttons, never silently on load.
- Icon path form `file,index` is the ordinal passed to `PrivateExtractIconsW` (negative = resource ID); `IIconProvider.CountIcons` uses the same call with no buffer. `IconPickerPage` fills its grid in `Dispatcher` background batches because shell32/imageres hold hundreds of icons.
- `Win32ShortcutResolver` calls `IShellLinkW` by vtable slot (GetPath 3, GetIDList 4, GetDescription 6, GetWorkingDirectory 8, GetArguments 10, GetIconLocation 16; `IShellLinkDataList.GetFlags` 6). Read the path with `SLGP_RAWPATH` so `%VARS%` stay portable; `ShellLauncher.Launch` expands them in the path, arguments and working folder.

- Packaged (MSIX/Store) apps have no file path: they are `DockItemKind.App` with `shell:AppsFolder\<AUMID>`. A shortcut to
  one yields the *bare* AUMID as its parsing name, which does not parse back, so it must get the prefix (`AppNames.Repair`
  fixes items saved without it, `AppNames.ShellPath` covers an App path typed without it). `AppNames.IsPackagedId` tells
  them from desktop programs, which also have AUMIDs; those stay `File` items with the `shell:AppsFolder\` name (as
  `Program`, Chrome web apps would lose their icon and arguments).
- A drag from `shell:AppsFolder` carries no `CF_HDROP`, only `Shell IDList Array`. File drags carry both, so the ID list is
  read only when there are no files. Its bytes come from another process: bounds-check before handing them to the shell.
- Only packaged *desktop* apps can be elevated (`System.AppUserModel.HostEnvironment` = 2; UWP apps report 1), so
  `IAppCatalog.CanElevate` gates both the switch and the `runas` verb.
- App icons come from `IShellItemImageFactory` (straight alpha); the shell image lists give packaged apps a small, padded one.
- "Run as a different user" is the shell verb `runasuser` (Program items; `Shortcuts.CanRunAsDifferentUser`: `.exe`, `.bat`,
  `.cmd`, `.msc`), so Windows handles the password. The call blocks while the prompt is open, so `ShellLauncher` makes it on its
  own STA thread with `ErrorDialog` on, and defaults the working folder to the program's (or System32). `RunAsAdmin` and
  `RunAsDifferentUser` exclude each other. When the target is replaced, app pick mode resets both, while `ConvertShortcut` resets
  `RunAsDifferentUser` and takes `RunAsAdmin` from the shortcut (a `.lnk`'s `SldfRunAsUser` bit means "as administrator").

## UI and localization

- Every user-visible text goes through `Loc.S` (`Strings`: English in `Strings.En.cs`, Russian in `Strings.Ru.cs`). Members are `required`, so a new text
  does not build until both languages have it. User data (dock names, item labels) is never translated; only newly created docks get a localized default name.
- `AppConfig.Language` is `null` (follow Windows), `"en"` or `"ru"`. The app runs with `InvariantGlobalization`, so the system language comes from
  `NativeWindow.GetUserUiPrimaryLanguage` (`GetUserDefaultUILanguage`), not from `CultureInfo`. `DockManager.SetLanguage` raises `Loc.Changed`: the settings
  window re-renders, docks rebuild their menus (`DockWindow.RebuildMenus`), the tray menu is rebuilt. Post the switch out of the combo's own event.
- Settings look: Windows 11 style. Theme brushes (`Nd*`) and the `card` / `flat` / `nav` / `danger` / `cell` classes live in `App.axaml`; glyphs are
  Segoe Fluent Icons code points in `Glyphs`. Style selectors must be `:is(Border).card`, not `Border.card`: `SettingsCard` is a `Border` subclass and a plain
  type selector matches the exact type only. Mica is requested with a solid themed fallback.
- Themes: `AppConfig.Theme` is `null` (follow Windows), `"light"`, `"dark"` or `"neon"`, applied by `Themes.Apply` (startup and `DockManager.SetTheme`).
  `Themes.Neon` is a custom `ThemeVariant` inheriting Dark, with its own `Nd*` dictionary in `App.axaml`. `FluentTheme.Palettes` throws for any variant
  but Light/Dark, so the pink accent is put into the Dark palette while neon is active and removed otherwise. `SettingsWindow.ApplyTheme` sets the
  `neon` class (title glow, nav bar, card hover edge) and drops Mica for neon. A debug build can take several seconds before the settings window paints.
- "Open file location": `DockManager.LocateTarget` (follows shortcuts to their target, searches `PATH` for bare names, null for links and `shell:`) and
  `ILauncher.Reveal` (`SHParseDisplayName` + `SHOpenFolderAndSelectItems`, `explorer /select` as fallback).
- Do not run `python` here, not even `python -`: the Store stub waits for input and hangs the shell call.

## Installer and versioning

- The MSI must list every file of the AOT publish folder (exe + `libSkiaSharp.dll`, `libHarfBuzzSharp.dll`, `av_libglesv2.dll`); without them the app dies in Skia init.
- Per-user WiX v5 MSI in `installer/NeoDock.Installer`: `dotnet build installer/NeoDock.Installer -c Release` (publishes the AOT exe itself,
  needs the MSVC environment via `vcvars64`) -> `installer/NeoDock.Installer/bin/Release/NeoDock.msi`. Installs to `%LocalAppData%\Programs\NeoDock`, no UAC, no wizard.
- The version lives only in the root `Directory.Build.props` (`<Version>`); the MSI takes it from the exe. To release, change one of the first three numbers.
  The `UpgradeCode` and the component GUID in `Package.wxs` must never change. The settings window footer shows the version.
- Release: bump `Directory.Build.props`, commit, then `git tag vX.Y.Z` and `git push origin master vX.Y.Z`. `.github/workflows/release.yml` builds the MSI on a
  Windows runner and creates the GitHub release (`NeoDock-X.Y.Z.msi`, generated notes); it fails if the tag differs from the file version.
  Run it by hand (Actions → Release → Run workflow) for a dry run that only keeps the MSI as an artifact. `vcvars64` is found via vswhere (local and CI).
- Autostart split: the MSI owns the `HKCU\...\Run` value `NeoDock` (so uninstall removes it); the app's checkbox only flips
  `...\Explorer\StartupApproved\Run` (the Task Manager switch), so updates keep the user's choice. Uninstall (not update) also deletes `%AppData%\NeoDock`.
- Updates: `GitHubUpdateSource` (Core) reads `repos/rKzenta/NeoDock/releases/latest` unauthenticated, so the repo must stay public; it picks the asset
  `NeoDock-*.msi` (naming comes from `release.yml`, renaming it breaks updates) and verifies size and the asset's `sha256:` digest. `UpdateManager`
  (App, owned by `DockManager.Updates`) checks 15 s after start and then daily (`AppConfig.CheckForUpdates`), manually from the About page; install runs
  `msiexec /i <msi> /passive /norestart` and exits (the MSI's `CloseApplication` + `LaunchNeoDock` restart the new version). No pop-ups: the tray gets an
  "Update to X" item and the About page a card. `--pretend-version x.y.z` fakes the running version for testing.
- Single instance: named mutex `Local\NeoDock.Instance`; a second launch signals `Local\NeoDock.ShowSettings`, which opens the settings window of the running one.

## Website

- `site/` is built with `npm run build` (needs Node 24) and deployed by `.github/workflows/pages.yml` on pushes to `master`
  touching `site/**` or `docs/images/**`. `base` is `/NeoDock/`; public files are referenced through `import.meta.env.BASE_URL`.
- Screenshots are globbed from `../docs/images/<theme>/` via the `@docs` Vite alias (`Screenshots.tsx`, theme switcher, Neon by
  default), so regenerating them updates the site.
- The download button and version come from `api.github.com/repos/rKzenta/NeoDock/releases/latest` at runtime (`site/src/release.ts`),
  picking the `NeoDock-*.msi` asset; it falls back to `/releases/latest`.
- `site/src/bar/` is a copy of `rKzenta.github.io/src/bar/` (the shared neon bar kit, the source of truth). Copy it over whole after
  changing it there. `site/public/art/` (`bartender-portrait.png`, `street-far.png`) comes from `rKzenta.github.io/public/art/`.
- The demo dock (`site/src/sections/Dock.tsx`) mirrors `DockWindow.StepMagnification`: only the glass under the pointer grows,
  fixed slots, `k = 1 - exp(-dt / 0.06)` per rAF frame, styles written to refs; the bounce is a separate offset channel.
