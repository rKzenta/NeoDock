# NeoDock — Plan

Reimplementation of the **panel (NeXuS dock)** functionality of Winstep Xtreme
(`C:\Program Files (x86)\Winstep`) in C# / Avalonia, shipped as a **NativeAOT**
`win-x64` application. This file is the living plan: update the status column and
the notes as work progresses.

## Goal and scope

In scope:
- Multiple docks across multiple monitors.
- Adding / editing / removing / reordering items, per-dock settings.
- Launching items (`.exe`, `.lnk`, `.url`, with arguments and working directory).
- Adjustable icon size and icon transparency.
- Activation animation: icon blinks or bounces when launched.
- One-time import of the existing Winstep configuration from the registry.

Out of scope (may be discussed later): WorkShelf tabs, skins/backgrounds/reflections,
magnification, item types 2 (internal `*NN` commands) and 3 (applets), non-Windows platforms.

Decisions confirmed with the user: docks only · Type-1 launchers only · new JSON config in
AppData plus a one-time registry importer · Windows-only, NativeAOT `win-x64`.

## Reverse-engineering findings

All panel data lives in `HKCU\Software\WinSTEP2000\WorkSHELF\Docks` (all values are strings).
No decompilation was required (Ghidra at `D:\User\Downloads\ghidra_11.4.1_PUBLIC` is available
if exact `Attr` flags are ever needed).

Per dock `N` (1-based): `DockName`, `DockPosX`/`DockPosY` (absolute virtual-desktop
coordinates — this is how multi-monitor placement works), `DockOrientation` (0=left, 1=right,
2=top, 3=bottom), `DockAlignment`, `DockIconSize`, `DockIconAlpha` (0–255), `DockIconBounce`,
`DockAttentionFx`, `DockRespectReserved` (AppBar), `DockAutoHideMode`, `DockLocked`,
`DockIconSpacing`, `DockNoItems`.

Per item `M` (0-based), keys prefixed with the dock number: `{N}Label{M}`, `{N}Path{M}`,
`{N}IconPath{M}`, `{N}StartPath{M}` (working dir), `{N}Arg{M}`, `{N}Attr{M}` (bitmask, not
decoded), `{N}Hotkey{M}`, `{N}Type{M}` (1 = launcher, 2 = internal command, 3 = applet).

Launching: `Process.Start` with `UseShellExecute=true` handles `.exe`, `.lnk` and `.url`.
`.url` files are INI files with `URL=` and `IconFile=`.

Open question: `DockAlignment` is read as 0–100 (default 50); the live data has 100 for docks
3 and 4, which is unverified.

## Architecture

Solution `NeoDock.slnx`, three projects:

- `src/NeoDock.Core` (`net10.0`) — config models, source-generated JSON store, platform
  interfaces (`IIconProvider`, `ILauncher`, `IScreenReserver`), `WinstepImporter`.
- `src/NeoDock.Platform.Windows` (`net10.0-windows`) — Win32 implementations: `ShellLauncher`,
  icon provider, AppBar reserver.
- `src/NeoDock.App` (`net10.0-windows`, Avalonia 12.1.4) — UI: one borderless, topmost,
  transparent window per dock, item controls, context menus, dialogs, animations.

AOT constraints: source-generated `System.Text.Json`, no reflection, compiled bindings,
P/Invoke only (no reflection-based COM). Publish must be free of trim/AOT warnings.

## Milestones

| # | Milestone | Status |
|---|-----------|--------|
| 1 | Solution scaffold + NativeAOT publish pipeline | Done (AOT exe 19 MB, warning-free, runs) |
| 2 | Config model, JSON store, registry importer; map PosX/PosY to monitor + alignment | Done (4 live docks imported to `%AppData%NeoDocknfig.json`; PosX/PosY are the dock top-left, alignment stored as center %) |
| 3 | Single dock renders imported items with real icons on the right monitor/edge | Done and verified by screenshot (all 4 docks, real icons incl. quoted paths) |
| 4 | Launching verified for `.exe`/`.lnk`/`.url` incl. args/workdir | `.exe` with args verified (Notepad opened win.ini); `.lnk`/`.url` not tested |
| 5 | Multi-dock / multi-monitor placement, AppBar reservation, auto-hide | Reservation verified (work area shrinks exactly by dock thickness on all 4 edges, restored on exit); auto-hide replaced by below-windows layering with edge-touch raise; layering, multi-monitor placement and edge triggers verified by the user |
| 6 | Context menu + add/edit/remove/reorder, per-dock settings | Done; settings window, drag-to-reorder (persisted) and tray menu implemented; settings window verified visually |
| 7 | Bounce / blink activation animation | Bounce verified by screenshot mid-animation; blink untested |
| 8 | Unified settings window with breadcrumbs (Docks › Dock › Items › Item), add/remove docks at runtime (`DockManager`) | Implemented, debug build 0 warnings; awaiting user verification |
| 9 | Live drag-to-reorder on the dock (icon follows pointer, neighbours slide aside) | Implemented; awaiting user verification |
| 10 | Drop files from Explorer onto a dock: inserted at the drop slot, then the item editor opens | Implemented; awaiting user verification |
| 11 | Locator arrow: "Find" button per dock on the Docks page; arrow stays over the dock being edited in settings (`DockMarker`) | Implemented, debug build 0 warnings; awaiting user verification, AOT publish not yet run |
| 12 | Item kinds (Program / File / Link) and standalone shortcuts: dropped `.lnk`/`.url` are read into a self-contained item; manual "Convert" for existing ones | Implemented, debug build 0 warnings; resolver and icons checked against real Start-menu shortcuts; AOT publish: 0 warnings; interactive drop of a `.lnk` on the AOT exe not yet verified |

## Verification

- `publish-aot.bat` → single AOT exe, no trim/AOT warnings, launches.
- First run imports all 4 docks and their Type-1 items with correct monitor/edge/icons.
- Clicking an item starts the target with correct args/working dir and plays the animation.
- Changing icon size / transparency applies live and persists in `config.json`.
- Moving a dock to another monitor works; reservation and auto-hide behave.

## Notes / log

- 2026-10-16: Milestone 1 done. Plan and CLAUDE.md written to the repo.
- 2026-10-16: Milestones 2-3 done: `Win32IconProvider` (PrivateExtractIcons + shell image lists via vtable call, .url IconFile=), `DockWindow` (code-built, one per dock), first-run registry import in `App.axaml.cs`. All 4 docks open at the expected edges on the single monitor. Next: AppBar reservation + auto-hide (5), menus/dialogs (6), then eyeball icons/animation and verify launching (4), re-run AOT publish.
- 2026-10-16: Milestones 5-6 implemented, AOT publish re-run: warning-free, exe starts. Remaining: visual verification (screen was locked), launch test (4), monitor-change handling in settings, hotkeys, dragging items to reorder, `.png` icon paths.
- 2026-10-16: Winstep closed for testing. Fixed: (a) importer treated `DockAutoHideMode=1` as auto-hide, but with `DockKeepVisible=True` it means "always visible", so only values >= 2 import as auto-hide; (b) AppBar reservation is now debounced (250 ms after the last size change) because the first layout passes report bogus bounds and the shell then resized the windows; (c) window is placed inside the rect returned by the shell. Screenshots are unreliable: the session flips between a locked 1920x1080 view and a 1280x720 view.
- 2026-10-16: Verified with Winstep closed: icons, launching with arguments, bounce, context menu, settings window. Fixed quoted paths (Overwolf) and made the settings window scrollable on small screens. AOT publish re-run: 0 warnings, exe runs. Remaining: hotkeys, drag-reorder on the dock, `.png` icons, tray/exit, auto-hide + multi-monitor verification, `.lnk`/`.url` launch tests.
- 2026-10-16: Fixed docks sitting one dock-thickness inside the screen edges. Cause: after AppBar registration the shell pulls windows into the new work area, and Avalonia's `Position` setter does not override that. Now `NativeWindow.Move` (SetWindowPos) places the window and a 700 ms re-assert pass runs after reservation settles. Verified: right/left/bottom docks flush with the monitor edges, top dock flush under the 40 px taskbar.
- 2026-10-16: Added drag-to-reorder on the dock (verified, respects Locked; Locked checkbox in settings), tray icon with per-dock settings + Exit, .png/.jpg icon paths, along-edge clamp so docks stay clear of the taskbar/other docks. AOT publish: warning check above. Remaining: hotkeys (Winstep Hotkey encoding unknown, e.g. '65'), auto-hide + multi-monitor + .lnk/.url verification.
- 2026-10-18: Multi-monitor hardening: `DockConfig.MonitorDevice` (GDI device name via `GetMonitorInfoW`) is resolved first by `ScreenResolver`, `MonitorIndex` is the fallback; settings combo shows device + resolution; `Screens.Changed` releases the AppBar and re-runs the settle/reserve pipeline. Auto-hide no longer hides while the context menu is open. `--config <path>` runs the app against a scratch config (skips the Winstep import). Debug build and AOT publish: 0 warnings; app starts with a scratch config containing `.url` + `.exe` items, Blink and auto-hide. Still NOT verified interactively: `.lnk`/`.url` click launch, Blink mid-animation, auto-hide hover behaviour, display-change re-reservation, second monitor (no hardware).
- 2026-10-18 (later): Verified on a 3-monitor setup (DISPLAY1 primary, DISPLAY2 portrait on the left, DISPLAY3 on the right) with `--config`: `.lnk` (opened `win.ini` in Notepad) and `.url` (Chrome opened example.com) launch by click; docks resolve to the right monitor by device name; auto-hide dock sits as a 2 px strip at the edge, reveals when the pointer touches it and hides again. Fixed: `MONITORINFOEX` marshalling (use `ushort`, a `char` field made the marshaller copy only one char) and a `Math.Clamp` min>max crash when a dock is first laid out on a non-primary monitor. Behaviour change requested by the user: docks no longer reserve screen space (reserving shifted other windows); the importer sets `ReserveScreenSpace=false`, `AutoHide=OnEdgeLeave`, and without a reservation the dock is placed inside the monitor work area so it keeps clear of a taskbar on the same edge. Real config patched accordingly (backup `config.json.bak`). Screenshots do not capture the dock windows in this session, so blink animation is still unverified.
- 2026-10-18 (dock layering + magnification): Auto-hide replaced by `AutoHideMode.BelowWindows` (value 1, so existing configs keep working): the dock is always on the desktop beneath other windows, no longer slides off-screen (that made it peek out on the neighbouring monitor). Touching the 3 px strip at the dock's outer edge raises it topmost; it drops back 400 ms after the pointer leaves (not while a menu is open or an item is pressed). Detection polls `GetCursorPos` every 30 ms because a covering window receives no pointer events. Added hover magnification (`DockConfig.Magnification`, default 1.5, settings slider): icons are scaled via render transforms from the docked edge, neighbours spread sideways, eased on a 16 ms timer; the window carries transparent padding for the growth. Magnification moves from out-of-scope to in-scope. Debug build: 0 warnings; verified interactively by the user (see the verification entry below).
- 2026-10-18 (feedback round 2): Magnification now grows only the hovered icon (neighbours shift by half its growth) and the item name is shown as a tooltip beside it. Edge trigger uses the monitor edge (not the work-area edge, which sat on the taskbar / reserved bars) and needs `RevealDelayMs` (default 300, settings slider) of dwell. Open context menus are dismissed by clicks in other processes (`GetAsyncKeyState` + `WindowFromPoint` in the poll). Icons: `.url` icon files read only the `[InternetShortcut]` section (the `.A`/`.W` sections hold UTF-7 duplicates that overrode the real path), exe targets use `PrivateExtractIcons` first, and the 256 px shell list is rejected when the icon is only drawn in its top-left corner (osu!). Verified by the user.

- 2026-10-18 (feedback round 3): Docks are named "<Edge> dock" (legacy "NeXuS" names migrate on load; the settings window title no longer says NeXuS and has a Name field). Magnification runs on display frames (`RequestAnimationFrame`) with time-based easing and high-quality bitmap interpolation instead of a 16 ms `DispatcherTimer`, whose uneven ticks made it look jerky.
- 2026-10-18 (user verification): Rounds 1-3 confirmed working by the user on the real config: below-windows layering with delayed edge-touch raise (all four edges, top/bottom at the real monitor edge), hovered-icon magnification with name label, outside-click menu dismissal, osu!/YouTube icons, smooth animation. AOT publish: 0 warnings. Still unverified: Blink animation, display-change re-reservation.
- 2026-10-18: Fixed dock flicker and unreliable edge touch: `Lower` is a single `HWND_BOTTOM` call, docks are `WS_EX_NOACTIVATE` (no activation-driven raises, menu close no longer desyncs `_raised`), `PollCursor` reconciles `_raised` with the real topmost state and keeps the dock up over the edge trigger strip. Removed the translucent bar background (now alpha 1 so gaps still hit-test). Build OK; awaiting user verification.
- 2026-10-18 (round 2): All docks rose together because Avalonia parents them to one hidden owner window -> docks are now detached (GWLP_HWNDPARENT=0, WS_EX_TOOLWINDOW). The 'dock stops appearing' bug (right dock, and any dock after its context menu) was a Default IME window owned by the activated dock making SetWindowPos(HWND_TOPMOST) a silent no-op -> ImmDisableIME for the UI thread. Verified by the user; debug logging removed.
- 2026-10-18 (magnification, in place): the hovered icon now grows without shifting its neighbours (spread transform removed); it is lifted above them with `ZIndex` while enlarged. Debug build: 0 warnings; awaiting user verification.
- 2026-10-18 (settings ecosystem): started milestones 8-10. Plan: `DockManager` owns docks/config/tray, one `SettingsWindow` with a breadcrumb navigation stack replaces `DockSettingsWindow` (dock page = dock settings only; items get their own pages), then live reorder with sliding neighbours, then Explorer file drop with insertion gap and item editor.
- 2026-10-18 (milestones 8-10 implemented): `DockManager` (owns config, dock windows, the settings window, tray menu rebuilds via `DocksChanged`) replaces the callbacks in `App`. `SettingsWindow` is a breadcrumb navigation stack (Docks › dock › Items › item) over pages in `Settings/` (`DocksPage` add/two-click remove/open, `DockPage` dock-only settings, `ItemsPage` list with icons + Add/Edit/Remove/Up/Down, `ItemPage` editor with Browse… and icon preview). Dock icons have their own context menu (Edit item…, Remove item, Dock settings…, Exit); an empty dock keeps a minimum size. Live reorder: the dragged icon follows the pointer while neighbours slide one slot (`ItemView.Shift` eased in the magnification frame loop). Explorer drops: `DragDrop` handlers on the bar open a half-slot gap at the insertion point, insert the dropped files there, then open the item editor (single file) or the Items page (several). `AlongRoom` now also covers half a slot so shifted end icons are not clipped. Debug build: 0 warnings. AOT: native code generation produced no warnings, but the final copy failed because the user's running `NeoDock.App.exe` (PID 16688) locks the publish output; re-run after closing it. Not yet verified interactively: everything above (needs a real pointer / Explorer drag).
- 2026-10-18 (feedback round 4): an empty dock shows a "+" placeholder (rounded dark box, tooltip, click opens the dock's Items page) that disappears with the first item and returns when the last is removed (it is part of `Rebuild`). Items launch only when the left button is released over the icon: pressing, leaving the icon and releasing cancels (matters on Locked docks and for moves under the drag threshold). Debug build: 0 warnings; AOT republish pending the user closing the running exe.
- 2026-10-19 (milestone 12, item kinds): `DockItem.Kind` (`Program` = 0 so legacy items are unchanged, `File`, `Link`) plus `RunAsAdmin`. `Win32ShortcutResolver` reads `.lnk` through `IShellLinkW`/`IPersistFile`/`IShellLinkDataList` vtable slots (raw target path, arguments, working dir, icon location, run-as-admin flag, advertised MSI targets, non-file-system targets as `shell:` names) and `.url` through the shared `UrlShortcutFile` parser (`file:` URLs become File items). `DockManager.CreateItem` resolves dropped/added shortcuts; existing shortcut items are NOT migrated automatically: ItemPage has "Convert to standalone item" and ItemsPage "Convert shortcuts" (keeps the item's own label/icon). Launcher applies args/workdir/`runas` to programs only. Link icons come from the protocol handler (`AssocQueryStringW`), `shell:` names are parsed to a PIDL for the icon. Known gap: an advertised MSI shortcut whose key path is a data file (the WSL Start-menu entries) resolves to that file.
