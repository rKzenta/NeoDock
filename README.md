<div align="center">

<img src="docs/images/banner.svg" width="100%" alt="NeoDock: a fast, lightweight dock launcher for Windows">

<img src="docs/images/icon.png" width="72" alt="NeoDock icon: three glasses on a neon tray">

# NeoDock

**A fast, lightweight dock launcher for Windows.**

**[Website](https://rkzenta.github.io/NeoDock/)** · **[Download](https://github.com/rKzenta/NeoDock/releases/latest)**

[![Latest release](https://img.shields.io/github/v/release/rKzenta/NeoDock?color=ff5fb8&labelColor=0a0510)](https://github.com/rKzenta/NeoDock/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/rKzenta/NeoDock/total?color=c084fc&labelColor=0a0510)](https://github.com/rKzenta/NeoDock/releases)
[![License: MIT](https://img.shields.io/github/license/rKzenta/NeoDock?color=9d4edd&labelColor=0a0510)](LICENSE)
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-ff5fb8?labelColor=0a0510)

<img src="docs/images/neon/dock.png" alt="A NeoDock dock at the bottom of the screen with one icon magnified under the pointer">

</div>

NeoDock puts the programs, folders and links you use most on docks along the edges of your screens.
It is a single native executable (no .NET runtime to install), starts instantly and stays out of the way.

## Features

- **Any number of docks** on any edge of any monitor, each with its own icon size, spacing, opacity and position along the edge.
- **Hover magnification**: the icon under the pointer grows and shows its name.
- **Programs, apps, files, folders and links**: arguments, working folder, *Run as administrator* and *Run as a different
  user* for programs; `.lnk` and `.url` shortcuts are turned into standalone items when you add them.
- **Microsoft Store and other packaged apps**: pick them from a searchable list or drag them onto a dock. They take
  arguments, and those that are desktop apps can also run as administrator.
- **Drag and drop**: drop files from Explorer or apps from `shell:AppsFolder` onto a dock to add them, drag icons to reorder
  them.
- **Icons from anywhere**: the target's own icon, any `.ico` / image file, or any icon inside an `.exe` / `.dll` through the icon picker.
- **Stay below windows**: a dock can sit beneath other windows and come up when the pointer rests on the screen edge;
  fullscreen games and videos do not trigger it.
- **Launch feedback**: icons bounce or blink when you start them.
- **Windows 11 style settings** with light, dark and Neon themes, English and Russian UI (follows the Windows language).
- **Built-in updates** from GitHub Releases, installed only after you confirm.

## Screenshots

| Dock settings | Items |
| --- | --- |
| ![Dock settings with placement preview](docs/images/neon/settings-dock.png) | ![List of the dock's items](docs/images/neon/settings-items.png) |
| **Item editor** | **About and updates** |
| ![Editing a dock item](docs/images/neon/settings-item.png) | ![About page with the update check](docs/images/neon/settings-about.png) |

## Installation

1. Download `NeoDock-X.Y.Z.msi` from the [latest release](https://github.com/rKzenta/NeoDock/releases/latest).
2. Run it. NeoDock installs for the current user into `%LocalAppData%\Programs\NeoDock`, without administrator rights
   and without a setup wizard, and starts right away.

The installer is not code-signed yet, so Windows SmartScreen may show *"Windows protected your PC"*.
Choose **More info → Run anyway** to continue.

**Requirements:** Windows 10 or 11, x64.

### Updating

NeoDock checks for a new release when it starts and once a day (switch it off under *Settings → General*), or on demand
under *Settings → About*. When one is available, the tray menu shows *Update to X.Y.Z…*; after you confirm, NeoDock downloads
the installer, verifies it, closes, updates itself and starts again. Installing a newer MSI by hand works the same way and
keeps your settings.

### Uninstalling

Remove NeoDock in *Settings → Apps → Installed apps*. This also deletes its settings in `%AppData%\NeoDock`.

## Using NeoDock

- **Add items**: drop files, folders, shortcuts or apps onto a dock, or use *Add items…* and *Add apps…* on the dock's
  *Items* page.
- **Right-click** an icon to edit or remove it, open its file location, or open the dock's settings.
- **Tray icon**: opens the settings for NeoDock or for a single dock, and exits the app.
- **Start with Windows** is on by default and can be switched off under *Settings → General*.
- Starting `NeoDock.exe` again while it runs opens the settings window of the running copy.

Settings are saved to `%AppData%\NeoDock\config.json`.

## Building from source

```powershell
dotnet build NeoDock.slnx                         # debug build
cmd.exe /c publish-aot.bat                        # NativeAOT exe
dotnet build installer/NeoDock.Installer -c Release   # MSI
```

The AOT publish needs the Visual Studio C++ build tools. See [docs/building.md](docs/building.md) for the details and the
release process, and [docs/architecture.md](docs/architecture.md) for how the code is organized.

## Changelog

See [CHANGELOG.md](CHANGELOG.md).

## License

NeoDock is released under the [MIT License](LICENSE).
