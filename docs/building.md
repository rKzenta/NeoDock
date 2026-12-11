# Building NeoDock

NeoDock ships as a self-contained NativeAOT executable for `win-x64`, packaged into a per-user MSI.

## Requirements

- Windows 10 or 11, x64.
- [.NET SDK 10](https://dotnet.microsoft.com/download).
- Visual Studio 2022 or 2026 (any edition, or the Build Tools) with the **Desktop development with C++** workload.
  NativeAOT links the executable with the MSVC linker. The build scripts find `vcvars64.bat` through `vswhere`, so the edition and
  install path do not matter.
- WiX Toolset 5 is restored from NuGet by the installer project; nothing to install.

## Debug build

```powershell
dotnet build NeoDock.slnx
```

The result runs as a normal JIT application from `src/NeoDock.App/bin/Debug/net10.0-windows/win-x64/NeoDock.exe`.

## NativeAOT publish

`publish-aot.bat` sets up the MSVC environment and publishes the app:

```powershell
cmd.exe /c publish-aot.bat
```

Output: `src/NeoDock.App/bin/x64/Release/net10.0-windows/win-x64/publish/`. The folder holds `NeoDock.exe` and three native
Avalonia libraries (`libSkiaSharp.dll`, `libHarfBuzzSharp.dll`, `av_libglesv2.dll`) that must stay next to it.
The publish must stay free of trim and AOT warnings.

## Installer

```powershell
dotnet build installer/NeoDock.Installer -c Release
```

The installer project runs the AOT publish itself and writes `installer/NeoDock.Installer/bin/Release/NeoDock.msi`.
The MSI installs per user into `%LocalAppData%\Programs\NeoDock` without UAC or a wizard, adds a Start-menu shortcut and the
autostart entry, closes a running NeoDock before it replaces files and starts the new version afterwards.
A real uninstall (not an update) also deletes the user's settings in `%AppData%\NeoDock`.

`UpgradeCode` and the component GUID in `Package.wxs` must never change, or updates stop replacing the old version.
When the AOT publish gains or loses a file, list it in `Package.wxs` as well.

## Versioning and releases

The version lives only in `Directory.Build.props` (`<Version>`). The exe, the settings window and the MSI all take it from there.

To release:

1. Bump `<Version>` (one of the first three numbers) and move the *Unreleased* entries in `CHANGELOG.md` under the new version.
2. Commit, then tag and push:
   ```powershell
   git tag vX.Y.Z
   git push origin master vX.Y.Z
   ```
3. `.github/workflows/release.yml` builds the MSI on a Windows runner and creates the GitHub release with `NeoDock-X.Y.Z.msi`
   and generated notes. The job fails if the tag does not match the version in `Directory.Build.props`.

Running the workflow by hand (*Actions → Release → Run workflow*) is a dry run: it builds the MSI and keeps it as a workflow
artifact without creating a release.

The in-app updater looks for an asset named `NeoDock-*.msi` in the latest non-draft, non-prerelease release. Keep that name.

## Testing switches

| Switch | Effect |
| --- | --- |
| `--config <path>` | Uses another config file and skips the single-instance check, so a test copy runs next to the real one. |
| `--settings [dock\|items\|item\|general\|about]` | Opens the settings window on that page at startup. |
| `--pretend-version <x.y.z>` | Makes the update check compare against this version instead of the real one. |

## Screenshots

The README images in `docs/images/` are made by `docs/images/capture.ps1`. It runs the published exe on a demo config with
standard Windows programs, so no personal items end up in the pictures. Run it again after visible UI changes:

```powershell
pwsh docs/images/capture.ps1
```
