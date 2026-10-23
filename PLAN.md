# NeoDock — Plan

A dock launcher for Windows in C# / Avalonia, shipped as a **NativeAOT**
`win-x64` application. This file is the living plan: update the status column and
the notes as work progresses.

## Goal and scope

In scope:
- Multiple docks across multiple monitors.
- Adding / editing / removing / reordering items, per-dock settings.
- Launching items (`.exe`, `.lnk`, `.url`, with arguments and working directory).
- Adjustable icon size and icon transparency.
- Activation animation: icon blinks or bounces when launched.

Out of scope (may be discussed later): hotkeys (dropped by the user), tabs, skins/backgrounds/reflections,
internal commands, applets, non-Windows platforms.

Decisions confirmed with the user: docks only · launchers only · JSON config in
AppData, no import from other products · Windows-only, NativeAOT `win-x64`.

## Architecture

Solution `NeoDock.slnx`, three projects:

- `src/NeoDock.Core` (`net10.0`) — config models, source-generated JSON store, platform
  interfaces (`IIconProvider`, `ILauncher`, `IScreenReserver`).
- `src/NeoDock.Platform.Windows` (`net10.0-windows`) — Win32 implementations: `ShellLauncher`,
  icon provider, AppBar reserver.
- `src/NeoDock.App` (`net10.0-windows`, Avalonia 12.1.4) — UI: one borderless, topmost,
  transparent window per dock, item controls, context menus, dialogs, animations.

AOT constraints: source-generated `System.Text.Json`, no reflection, compiled bindings,
source-generated `LibraryImport` P/Invoke only (no reflection-based COM). Publish must be free of trim/AOT warnings.

## Milestones

| # | Milestone | Status |
|---|-----------|--------|
| 1 | Solution scaffold + NativeAOT publish pipeline | Done (AOT exe 19 MB, warning-free, runs) |
| 2 | Config model, JSON store; monitor + alignment placement | Done (alignment stored as center %) |
| 3 | Dock renders items with real icons on the right monitor/edge | Done and verified by screenshot (real icons incl. quoted paths) |
| 4 | Launching verified for `.exe`/`.lnk`/`.url` incl. args/workdir | Done; `.exe` with args, `.lnk` and `.url` verified (the latter two also by the user) |
| 5 | Multi-dock / multi-monitor placement, AppBar reservation, auto-hide | Reservation verified (work area shrinks exactly by dock thickness on all 4 edges, restored on exit); auto-hide replaced by below-windows layering with edge-touch raise; layering, multi-monitor placement and edge triggers verified by the user |
| 6 | Context menu + add/edit/remove/reorder, per-dock settings | Done; settings window, drag-to-reorder (persisted) and tray menu implemented; settings window verified visually |
| 7 | Bounce / blink activation animation | Bounce and Blink verified by the user; Blink now flashes the icon white instead of dimming it (awaiting user verification) |
| 8 | Unified settings window with breadcrumbs (Docks › Dock › Items › Item), add/remove docks at runtime (`DockManager`) | Implemented, debug build 0 warnings; awaiting user verification |
| 9 | Live drag-to-reorder on the dock (icon follows pointer, neighbours slide aside) | Implemented; awaiting user verification |
| 10 | Drop files from Explorer onto a dock: inserted at the drop slot, then the item editor opens | Implemented; awaiting user verification |
| 11 | Locator arrow: "Find" button per dock on the Docks page; arrow stays over the dock being edited in settings (`DockMarker`) | Implemented, debug build 0 warnings; awaiting user verification, AOT publish not yet run |
| 12 | Item kinds (Program / File / Link) and standalone shortcuts: dropped `.lnk`/`.url` are read into a self-contained item; manual "Convert" for existing ones | Implemented, debug build 0 warnings; resolver and icons checked against real Start-menu shortcuts; AOT publish: 0 warnings; interactive drop of a `.lnk` on the AOT exe not yet verified |
| 13 | Icon picker: "Pick…" next to the icon path (and automatically after browsing a multi-icon `.exe`/`.dll`/`.icl`) opens a grid of all icons in the file; stores `file,index` | Done: debug build and AOT publish 0 warnings; verified by the user on the AOT exe |
| 14 | Version 1.0.0 (`Directory.Build.props`, shown in the settings window), per-user MSI installer with Start-menu shortcut, autostart setting (default on), in-place update and full cleanup on uninstall, single instance | MSI builds with 0 warnings; install, same-version update, second-launch guard and uninstall cleanup verified on the machine (autostart checkbox and the version footer not yet seen by the user) |
| 15 | GitHub Actions release: pushing tag `vX.Y.Z` builds the MSI and publishes a GitHub release; `vcvars64` located via vswhere | Done: dry run and the `v1.0.0` tag run green on the `windows-2025-vs2026` runner, release published; the downloaded MSI installed and started (verified by the user) |
| 16 | No edge reveal while a fullscreen app (game, video) covers the dock's monitor | Implemented, debug build 0 warnings; AOT publish and test with NTE not yet run |

## Verification

- `publish-aot.bat` → single AOT exe, no trim/AOT warnings, launches.
- First run creates one starter dock.
- Clicking an item starts the target with correct args/working dir and plays the animation.
- Changing icon size / transparency applies live and persists in `config.json`.
- Moving a dock to another monitor works; reservation and auto-hide behave.

## Notes / log

- 2026-10-16: Milestone 1 done. Plan and CLAUDE.md written to the repo.
- 2026-10-16: Milestones 2-3 done: `Win32IconProvider` (PrivateExtractIcons + shell image lists via vtable call, .url IconFile=), `DockWindow` (code-built, one per dock). Docks open at the expected edges on the single monitor. Next: AppBar reservation + auto-hide (5), menus/dialogs (6), then eyeball icons/animation and verify launching (4), re-run AOT publish.
- 2026-10-16: Milestones 5-6 implemented, AOT publish re-run: warning-free, exe starts. Remaining: visual verification (screen was locked), launch test (4), monitor-change handling in settings, hotkeys, dragging items to reorder, `.png` icon paths.
- 2026-10-16: Fixed: (a) AppBar reservation is now debounced (250 ms after the last size change) because the first layout passes report bogus bounds and the shell then resized the windows; (b) window is placed inside the rect returned by the shell. Screenshots are unreliable: the session flips between a locked 1920x1080 view and a 1280x720 view.
- 2026-10-16: Verified: icons, launching with arguments, bounce, context menu, settings window. Fixed quoted paths (Overwolf) and made the settings window scrollable on small screens. AOT publish re-run: 0 warnings, exe runs. Remaining: hotkeys, drag-reorder on the dock, `.png` icons, tray/exit, auto-hide + multi-monitor verification, `.lnk`/`.url` launch tests.
- 2026-10-16: Fixed docks sitting one dock-thickness inside the screen edges. Cause: after AppBar registration the shell pulls windows into the new work area, and Avalonia's `Position` setter does not override that. Now `NativeWindow.Move` (SetWindowPos) places the window and a 700 ms re-assert pass runs after reservation settles. Verified: right/left/bottom docks flush with the monitor edges, top dock flush under the 40 px taskbar.
- 2026-10-16: Added drag-to-reorder on the dock (verified, respects Locked; Locked checkbox in settings), tray icon with per-dock settings + Exit, .png/.jpg icon paths, along-edge clamp so docks stay clear of the taskbar/other docks. AOT publish: warning check above. Remaining: hotkeys, auto-hide + multi-monitor + .lnk/.url verification.
- 2026-10-18: Multi-monitor hardening: `DockConfig.MonitorDevice` (GDI device name via `GetMonitorInfoW`) is resolved first by `ScreenResolver`, `MonitorIndex` is the fallback; settings combo shows device + resolution; `Screens.Changed` releases the AppBar and re-runs the settle/reserve pipeline. Auto-hide no longer hides while the context menu is open. `--config <path>` runs the app against a scratch config. Debug build and AOT publish: 0 warnings; app starts with a scratch config containing `.url` + `.exe` items, Blink and auto-hide. Still NOT verified interactively: `.lnk`/`.url` click launch, Blink mid-animation, auto-hide hover behaviour, display-change re-reservation, second monitor (no hardware).
- 2026-10-18 (later): Verified on a 3-monitor setup (DISPLAY1 primary, DISPLAY2 portrait on the left, DISPLAY3 on the right) with `--config`: `.lnk` (opened `win.ini` in Notepad) and `.url` (Chrome opened example.com) launch by click; docks resolve to the right monitor by device name; auto-hide dock sits as a 2 px strip at the edge, reveals when the pointer touches it and hides again. Fixed: `MONITORINFOEX` marshalling (use `ushort`, a `char` field made the marshaller copy only one char) and a `Math.Clamp` min>max crash when a dock is first laid out on a non-primary monitor. Behaviour change requested by the user: docks no longer reserve screen space (reserving shifted other windows); new docks default to `ReserveScreenSpace=false`, and without a reservation the dock is placed inside the monitor work area so it keeps clear of a taskbar on the same edge. Real config patched accordingly (backup `config.json.bak`). Screenshots do not capture the dock windows in this session, so blink animation is still unverified.
- 2026-10-18 (dock layering + magnification): Auto-hide replaced by `AutoHideMode.BelowWindows` (value 1, so existing configs keep working): the dock is always on the desktop beneath other windows, no longer slides off-screen (that made it peek out on the neighbouring monitor). Touching the 3 px strip at the dock's outer edge raises it topmost; it drops back 400 ms after the pointer leaves (not while a menu is open or an item is pressed). Detection polls `GetCursorPos` every 30 ms because a covering window receives no pointer events. Added hover magnification (`DockConfig.Magnification`, default 1.5, settings slider): icons are scaled via render transforms from the docked edge, neighbours spread sideways, eased on a 16 ms timer; the window carries transparent padding for the growth. Magnification moves from out-of-scope to in-scope. Debug build: 0 warnings; verified interactively by the user (see the verification entry below).
- 2026-10-18 (feedback round 2): Magnification now grows only the hovered icon (neighbours shift by half its growth) and the item name is shown as a tooltip beside it. Edge trigger uses the monitor edge (not the work-area edge, which sat on the taskbar / reserved bars) and needs `RevealDelayMs` (default 300, settings slider) of dwell. Open context menus are dismissed by clicks in other processes (`GetAsyncKeyState` + `WindowFromPoint` in the poll). Icons: `.url` icon files read only the `[InternetShortcut]` section (the `.A`/`.W` sections hold UTF-7 duplicates that overrode the real path), exe targets use `PrivateExtractIcons` first, and the 256 px shell list is rejected when the icon is only drawn in its top-left corner (osu!). Verified by the user.

- 2026-10-18 (feedback round 3): Docks are named "<Edge> dock" (the settings window has a Name field). Magnification runs on display frames (`RequestAnimationFrame`) with time-based easing and high-quality bitmap interpolation instead of a 16 ms `DispatcherTimer`, whose uneven ticks made it look jerky.
- 2026-10-18 (user verification): Rounds 1-3 confirmed working by the user on the real config: below-windows layering with delayed edge-touch raise (all four edges, top/bottom at the real monitor edge), hovered-icon magnification with name label, outside-click menu dismissal, osu!/YouTube icons, smooth animation. AOT publish: 0 warnings. Still unverified: Blink animation, display-change re-reservation.
- 2026-10-18: Fixed dock flicker and unreliable edge touch: `Lower` is a single `HWND_BOTTOM` call, docks are `WS_EX_NOACTIVATE` (no activation-driven raises, menu close no longer desyncs `_raised`), `PollCursor` reconciles `_raised` with the real topmost state and keeps the dock up over the edge trigger strip. Removed the translucent bar background (now alpha 1 so gaps still hit-test). Build OK; awaiting user verification.
- 2026-10-18 (round 2): All docks rose together because Avalonia parents them to one hidden owner window -> docks are now detached (GWLP_HWNDPARENT=0, WS_EX_TOOLWINDOW). The 'dock stops appearing' bug (right dock, and any dock after its context menu) was a Default IME window owned by the activated dock making SetWindowPos(HWND_TOPMOST) a silent no-op -> ImmDisableIME for the UI thread. Verified by the user; debug logging removed.
- 2026-10-18 (magnification, in place): the hovered icon now grows without shifting its neighbours (spread transform removed); it is lifted above them with `ZIndex` while enlarged. Debug build: 0 warnings; awaiting user verification.
- 2026-10-18 (settings ecosystem): started milestones 8-10. Plan: `DockManager` owns docks/config/tray, one `SettingsWindow` with a breadcrumb navigation stack replaces `DockSettingsWindow` (dock page = dock settings only; items get their own pages), then live reorder with sliding neighbours, then Explorer file drop with insertion gap and item editor.
- 2026-10-18 (milestones 8-10 implemented): `DockManager` (owns config, dock windows, the settings window, tray menu rebuilds via `DocksChanged`) replaces the callbacks in `App`. `SettingsWindow` is a breadcrumb navigation stack (Docks › dock › Items › item) over pages in `Settings/` (`DocksPage` add/two-click remove/open, `DockPage` dock-only settings, `ItemsPage` list with icons + Add/Edit/Remove/Up/Down, `ItemPage` editor with Browse… and icon preview). Dock icons have their own context menu (Edit item…, Remove item, Dock settings…, Exit); an empty dock keeps a minimum size. Live reorder: the dragged icon follows the pointer while neighbours slide one slot (`ItemView.Shift` eased in the magnification frame loop). Explorer drops: `DragDrop` handlers on the bar open a half-slot gap at the insertion point, insert the dropped files there, then open the item editor (single file) or the Items page (several). `AlongRoom` now also covers half a slot so shifted end icons are not clipped. Debug build: 0 warnings. AOT: native code generation produced no warnings, but the final copy failed because the user's running `NeoDock.App.exe` (PID 16688) locks the publish output; re-run after closing it. Not yet verified interactively: everything above (needs a real pointer / Explorer drag).
- 2026-10-18 (feedback round 4): an empty dock shows a "+" placeholder (rounded dark box, tooltip, click opens the dock's Items page) that disappears with the first item and returns when the last is removed (it is part of `Rebuild`). Items launch only when the left button is released over the icon: pressing, leaving the icon and releasing cancels (matters on Locked docks and for moves under the drag threshold). Debug build: 0 warnings; AOT republish pending the user closing the running exe.
- 2026-10-19 (milestone 12, item kinds): `DockItem.Kind` (`Program` = 0 so legacy items are unchanged, `File`, `Link`) plus `RunAsAdmin`. `Win32ShortcutResolver` reads `.lnk` through `IShellLinkW`/`IPersistFile`/`IShellLinkDataList` vtable slots (raw target path, arguments, working dir, icon location, run-as-admin flag, advertised MSI targets, non-file-system targets as `shell:` names) and `.url` through the shared `UrlShortcutFile` parser (`file:` URLs become File items). `DockManager.CreateItem` resolves dropped/added shortcuts; existing shortcut items are NOT migrated automatically: ItemPage has "Convert to standalone item" and ItemsPage "Convert shortcuts" (keeps the item's own label/icon). Launcher applies args/workdir/`runas` to programs only. Link icons come from the protocol handler (`AssocQueryStringW`), `shell:` names are parsed to a PIDL for the icon. Known gap: an advertised MSI shortcut whose key path is a data file (the WSL Start-menu entries) resolves to that file.
- 2026-10-19: Removed the registry import and the legacy name migration; NeoDock owns its config and a fresh install starts with one "Bottom dock".
- 2026-10-19: Hotkeys dropped from the scope (`DockItem.Hotkey` removed). Blink now fades a white silhouette of the icon (`ItemView._flash`, opacity mask from the icon bitmap) over it three times instead of dimming; the image and the overlay share one transformed panel. Display-change re-reservation stays unverified (docks do not reserve space by default); a dock whose monitor is gone falls back to the same index / last monitor.
- 2026-10-19 (milestone 14): exe renamed `NeoDock.exe` (+ app icon `Assets/NeoDock.ico`); `IAutoStart`/`RegistryAutoStart`; `SingleInstance` (mutex + event, second launch opens settings); WiX project `installer/NeoDock.Installer` adapted from VeyonGuard (perUser scope, `CloseApplication` before files change, launch after install, user-data cleanup only on a real uninstall). Details in CLAUDE.md.
- 2026-10-19 (milestone 15): `.github/workflows/release.yml` (tag `v*` -> checks the tag against `Directory.Build.props`, `dotnet build installer/NeoDock.Installer -c Release`, `gh release create` with `NeoDock-<version>.msi` and generated notes; `workflow_dispatch` = dry run with an artifact). `wixproj` and `publish-aot.bat` find `vcvars64.bat` with vswhere instead of the fixed VS 2026 path.
- 2026-10-19: Release workflow verified. Dry run succeeded (MSI 13 MB, 0 warnings), actions moved to checkout@v7 / setup-dotnet@v6 / upload-artifact@v7 (Node 24), tag `v1.0.0` produced the first GitHub release, and the user installed its MSI successfully.
