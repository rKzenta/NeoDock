<#
.SYNOPSIS
    Regenerates the README screenshots in docs/images.

.DESCRIPTION
    For each theme, sets a desktop background that suits it, starts the published NeoDock.exe on a demo config with
    standard Windows programs (English UI, no update check, that theme) and captures into docs/images/<theme>/:
      dock.png            the bottom dock with one magnified icon
      settings-*.png      the settings window on the dock, items, item and about pages
    The previous wallpaper and desktop color are restored at the end. Only the NeoDock processes started here are
    stopped. Run on the primary monitor at 100 % scaling for crisp images.
.PARAMETER Theme
    light, dark, neon or all (default). Neon uses wallpaper-neon.png (pixel art from the rkzenta.github.io street scene).
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\..\src\NeoDock.App\bin\x64\Release\net10.0-windows\win-x64\publish\NeoDock.exe'),
    [ValidateSet('light', 'dark', 'neon', 'all')][string]$Theme = 'all'
)

# Desktop behind each theme: a solid color, or a wallpaper image (stretched to fill).
$Backgrounds = @{
    light = @{ Color = @(206, 200, 222) }
    dark  = @{ Color = @(24, 22, 30) }
    neon  = @{ Color = @(26, 13, 36); Image = (Join-Path $PSScriptRoot 'wallpaper-neon.png') }
}

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class Capture
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(int action, int param, string value, int flags);
    [DllImport("user32.dll")] public static extern bool SetSysColors(int count, int[] elements, int[] colors);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT rect, int size);

    public static List<IntPtr> Windows(uint pid)
    {
        var list = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner == pid && IsWindowVisible(h)) list.Add(h);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public static string Title(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>The visible frame without the invisible resize borders.</summary>
    public static RECT Frame(IntPtr hwnd)
    {
        RECT r;
        if (DwmGetWindowAttribute(hwnd, 9, out r, Marshal.SizeOf(typeof(RECT))) != 0) GetWindowRect(hwnd, out r);
        return r;
    }
}
'@

# Physical pixels everywhere, whatever the scaling.
[Capture]::SetProcessDpiAwarenessContext([IntPtr]::new(-4)) | Out-Null

$Exe = (Resolve-Path $Exe).Path
$out = $PSScriptRoot

function Set-DesktopColor([int[]]$c) {
    $rgb = $c[0] -bor ($c[1] -shl 8) -bor ($c[2] -shl 16)
    Set-ItemProperty 'HKCU:\Control Panel\Colors' -Name Background -Value ($c -join ' ')
    [Capture]::SetSysColors(1, @(1), @($rgb)) | Out-Null           # COLOR_DESKTOP
}

function Set-Desktop($bg) {
    Set-DesktopColor $bg.Color
    $image = if ($bg.Image -and (Test-Path $bg.Image)) { (Resolve-Path $bg.Image).Path } else { '' }
    Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name WallpaperStyle -Value '10'   # fill
    Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name TileWallpaper -Value '0'
    [Capture]::SystemParametersInfo(0x14, 0, $image, 3) | Out-Null  # SPI_SETDESKWALLPAPER, persist and broadcast
}

# What to put back afterwards.
$saved = @{
    Wallpaper = (Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper
    Style     = (Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallpaperStyle
    Tile      = (Get-ItemProperty 'HKCU:\Control Panel\Desktop').TileWallpaper
    Color     = [int[]]((Get-ItemProperty 'HKCU:\Control Panel\Colors').Background -split ' ')
}

function Save-Region([int]$x, [int]$y, [int]$w, [int]$h, [string]$name) {
    $dir = Split-Path (Join-Path $out $name)
    New-Item -ItemType Directory -Force $dir | Out-Null
    $bmp = [System.Drawing.Bitmap]::new($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($x, $y, 0, 0, [System.Drawing.Size]::new($w, $h))
    $g.Dispose()
    $bmp.Save((Join-Path $out $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "saved $name ($w x $h)"
}

function Write-DemoConfig([string]$path, [string]$theme) {
    $items = @(
        @{ Kind = 0; Label = 'File Explorer'; Path = 'C:\Windows\explorer.exe' }
        @{ Kind = 0; Label = 'Microsoft Edge'; Path = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe' }
        @{ Kind = 0; Label = 'PowerShell'; Path = 'C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe' }
        @{ Kind = 0; Label = 'Notepad'; Path = 'C:\Windows\System32\notepad.exe' }
        @{ Kind = 3; Label = 'Calculator'; Path = 'shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App' }
        @{ Kind = 0; Label = 'Task Manager'; Path = 'C:\Windows\System32\Taskmgr.exe' }
        @{ Kind = 0; Label = 'Control Panel'; Path = 'C:\Windows\System32\control.exe' }
        @{ Kind = 0; Label = 'Remote Desktop'; Path = 'C:\Windows\System32\mstsc.exe' }
        @{ Kind = 0; Label = 'Registry Editor'; Path = 'C:\Windows\regedit.exe' }
        @{ Kind = 1; Label = 'Public Documents'; Path = 'C:\Users\Public\Documents' }
        # Protocol links take the handler's icon, which is often blank; give this one its own.
        @{ Kind = 2; Label = 'Settings'; Path = 'ms-settings:'; IconPath = 'C:\Windows\ImmersiveControlPanel\SystemSettings.exe,0' }
    )
    $config = @{
        Language = 'en'
        Theme = $theme
        CheckForUpdates = $false
        Docks = @(@{
            Name = 'Bottom dock'; MonitorIndex = 0; MonitorDevice = '\\.\DISPLAY1'; Edge = 3; AlignmentPercent = 50
            IconSize = 56; IconAlpha = 255; ActivationFx = 2; ReserveScreenSpace = $false; AutoHide = 0; Locked = $false
            IconSpacing = 10; Magnification = 1.8; RevealDelayMs = 300; Items = $items
        })
    }
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    $config | ConvertTo-Json -Depth 6 | Set-Content -Path $path -Encoding utf8
}

function Start-NeoDock([string]$config, [string[]]$extra) {
    $argList = @('--config', "`"$config`"") + $extra
    $p = Start-Process $Exe -ArgumentList $argList -PassThru
    Start-Sleep -Seconds 4
    return $p
}

function Find-Dock($p) {
    $primary = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea   # the dock sits above the taskbar
    # A freshly published exe can take several seconds to show its dock (first-run scan), so poll for a while.
    $deadline = (Get-Date).AddSeconds(15)
    do {
        foreach ($h in [Capture]::Windows([uint32]$p.Id)) {
            $r = [Capture]::Frame($h)
            if ([Capture]::Title($h) -ne 'NeoDock settings' -and $r.Bottom -ge $primary.Bottom - 2 -and ($r.Right - $r.Left) -gt 200) { return $r }
        }
        Start-Sleep -Milliseconds 500
    } while ((Get-Date) -lt $deadline)
    throw 'Dock window not found'
}

Add-Type -AssemblyName System.Windows.Forms
$park = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$parkX = $park.Right - 5; $parkY = $park.Top + 5
$config = Join-Path $env:TEMP 'NeoDock-demo\config.json'

$themes = if ($Theme -eq 'all') { @('neon', 'dark', 'light') } else { @($Theme) }
try {
    foreach ($name in $themes) {
        Write-Host "== $name"
        Set-Desktop $Backgrounds[$name]
        Write-DemoConfig $config $name
        Start-Sleep -Seconds 4     # let the shell repaint the desktop behind the transparent dock


        # Dock with the pointer on the third icon so it is magnified and shows its name.
        [Capture]::SetCursorPos($parkX, $parkY) | Out-Null
        $p = Start-NeoDock $config @()
        try {
            $r = Find-Dock $p
            $w = $r.Right - $r.Left
            $slots = 11; $slot = $w / ($slots + 1)    # the window has half a slot of padding at both ends
            $x = [int]($r.Left + $slot * 3)
            $y = $r.Bottom - 40
            for ($i = 0; $i -le 10; $i++) {             # glide in so the app sees pointer moves, not a jump
                [Capture]::SetCursorPos($x, $y - 120 + $i * 12) | Out-Null
                Start-Sleep -Milliseconds 40
            }
            Start-Sleep -Milliseconds 1500
            $pad = 60
            Save-Region ($r.Left - $pad) ($r.Top - $pad) ($w + 2 * $pad) ($r.Bottom - $r.Top + $pad) "$name/dock.png"
        }
        finally {
            [Capture]::SetCursorPos($parkX, $parkY) | Out-Null
            Stop-Process -Id $p.Id -Force
        }

        foreach ($page in 'dock', 'items', 'item', 'about') {
            $p = Start-NeoDock $config @('--settings', $page)
            try {
                $window = [Capture]::Windows([uint32]$p.Id) | Where-Object { [Capture]::Title($_) -eq 'NeoDock settings' } | Select-Object -First 1
                if (-not $window) { throw "Settings window not found for $page" }
                [Capture]::SetForegroundWindow($window) | Out-Null
                Start-Sleep -Milliseconds 1200
                $f = [Capture]::Frame($window)
                Save-Region $f.Left $f.Top ($f.Right - $f.Left) ($f.Bottom - $f.Top) "$name/settings-$page.png"
            }
            finally {
                Stop-Process -Id $p.Id -Force
            }
        }
    }
}
finally {
    if ($null -ne $saved.Style) { Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name WallpaperStyle -Value $saved.Style }
    if ($null -ne $saved.Tile) { Set-ItemProperty 'HKCU:\Control Panel\Desktop' -Name TileWallpaper -Value $saved.Tile }
    Set-DesktopColor $saved.Color
    [Capture]::SystemParametersInfo(0x14, 0, [string]$saved.Wallpaper, 3) | Out-Null
    Write-Host 'desktop restored'
}
