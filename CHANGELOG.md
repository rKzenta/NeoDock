# Changelog

All notable changes to NeoDock are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.2.2] - 2026-12-27

### Fixed
- The tray menu now shows a dock's new name right after it is renamed. It kept the old name until the menu was rebuilt
  for another reason or NeoDock was restarted.

## [1.2.1] - 2026-12-24

### Fixed
- Environment variables in an item's arguments are now expanded at launch. Items imported from shortcuts such as
  *Group Policy Management* failed to open because `%SystemRoot%` reached the program literally.

## [1.2.0] - 2026-12-24

### Added
- Packaged (Microsoft Store / MSIX) apps as a new item type, *App*, with arguments and, for packaged desktop apps,
  *Run as administrator*.
- *Installed apps* page: search the packaged apps and add them to a dock (*Add apps…* on the *Items* page).
- Apps can be dragged onto a dock, for example from `shell:AppsFolder`.
- Project website at https://rkzenta.github.io/NeoDock/ with a live demo dock, features, screenshots and the
  install steps, deployed from `site/` by GitHub Actions.
- Screenshots of all three themes (Neon, Dark, Light); the README now shows the Neon ones. `capture.ps1` takes a
  `-Theme` switch, uses a matching desktop background per theme and restores your wallpaper afterwards.
- *Run as a different user* for programs (`.exe`, `.bat`, `.cmd`, `.msc`): Windows asks for the account at every
  start, NeoDock stores nothing.

### Fixed
- Shortcuts to Store apps became items without an icon or a working target. Items already saved that way are repaired
  at startup.

## [1.1.4] - 2026-12-12

### Added
- Theme setting in *General*: System default, Light, Dark or Neon. Neon is a dark violet look with a pink accent, a neon
  bar on the selected sidebar entry and a soft glow on the page title.

### Changed
- New app icon: three glasses on a neon tray, drawn as pixel art with hand-tuned 16 and 32 px frames so it stays sharp
  in the tray and the taskbar.
- README: animated banner and restyled badges.

## [1.1.3] - 2026-12-11

### Added
- Right-click menu on the docks in the settings sidebar: Items, Find on screen, Duplicate, Move up / Move down and
  Remove dock (with the same confirmation).

## [1.1.2] - 2026-12-11

### Changed
- Confirmation flyouts (remove dock, install update) now have a title, an explanation and a Cancel button.

## [1.1.1] - 2026-12-11

### Added
- Update check against GitHub Releases: automatic on start and once a day (can be turned off in *General*) and manual
  from the *About* page. A newer version is offered in the tray menu and on the *About* page; after confirmation the
  installer is downloaded, verified (size and SHA-256) and started with a progress bar only.
- `--pretend-version <x.y.z>` command-line switch to test the update flow.

## [1.1.0] - 2026-12-11

### Added
- Redesigned settings window in the Windows 11 style: sidebar, card pages, live placement preview, Mica backdrop.
- Russian and English UI with a live language switch (follows the Windows language by default).
- "Open file location" in the dock icon menu and in the item editor.
- Context menus with icons; `--settings [dock|items|item|general|about]` switch to open the settings on a page.

## [1.0.1] - 2026-10-23

### Fixed
- The edge-touch reveal of a below-windows dock no longer fires while a fullscreen app (game, video) covers the monitor.

## [1.0.0] - 2026-10-19

### Added
- Multiple docks on any screen edge and monitor; icon size, spacing, opacity and hover magnification per dock.
- Launcher items: programs (arguments, working directory, run as administrator), files, folders and links;
  standalone items made from `.lnk` / `.url` shortcuts.
- Drag items on the dock to reorder them, drop files from Explorer to add them, pick icons from any `.exe` / `.dll` / `.ico` / image.
- Launch animations (bounce, blink) and an optional "below windows" mode that raises the dock when the pointer touches the screen edge.
- Per-user MSI installer (no administrator rights), optional start with Windows, single running instance.
- NativeAOT build; GitHub Actions workflow that publishes the MSI for every `v*` tag.

[Unreleased]: https://github.com/rKzenta/NeoDock/compare/v1.2.2...HEAD
[1.2.2]: https://github.com/rKzenta/NeoDock/compare/v1.2.1...v1.2.2
[1.2.1]: https://github.com/rKzenta/NeoDock/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/rKzenta/NeoDock/compare/v1.1.4...v1.2.0
[1.1.4]: https://github.com/rKzenta/NeoDock/compare/v1.1.3...v1.1.4
[1.1.3]: https://github.com/rKzenta/NeoDock/compare/v1.1.2...v1.1.3
[1.1.2]: https://github.com/rKzenta/NeoDock/compare/v1.1.1...v1.1.2
[1.1.1]: https://github.com/rKzenta/NeoDock/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/rKzenta/NeoDock/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/rKzenta/NeoDock/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/rKzenta/NeoDock/releases/tag/v1.0.0
