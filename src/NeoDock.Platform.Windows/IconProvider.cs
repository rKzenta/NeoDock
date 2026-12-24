using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Extracts item icons through plain Win32 calls (AOT-safe, no COM interop classes).
/// Resolution order: explicit icon path (including a .url file's IconFile=), then the
/// shell icon of the target (which follows .lnk shortcuts and file associations).
/// </summary>
public sealed unsafe partial class Win32IconProvider : IIconProvider
{
    private readonly ConcurrentDictionary<(string Key, int Size), IconBitmap?> _cache = new();

    public IconBitmap? GetIcon(DockItem item, int sizePx)
    {
        var key = $"{item.Kind}|{item.IconPath}|{item.Path}";
        return _cache.GetOrAdd((key, sizePx), _ => Extract(item, sizePx));
    }

    public int CountIcons(string file)
    {
        file = Environment.ExpandEnvironmentVariables(file).Trim('"');
        if (!File.Exists(file)) return 0;
        var n = PrivateExtractIconsW(file, 0, 0, 0, null, null, 0, 0);
        return n == uint.MaxValue ? 0 : (int)n;
    }

    // Not cached: the icon picker renders each icon once.
    public IconBitmap? GetIcon(string file, int index, int sizePx) =>
        FromIconFile(Environment.ExpandEnvironmentVariables(file).Trim('"'), sizePx, index);

    private static IconBitmap? Extract(DockItem item, int size)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(item.IconPath))
            {
                var bmp = FromIconPath(Environment.ExpandEnvironmentVariables(item.IconPath).Trim('"'), size);
                if (bmp != null) return bmp;
            }

            // Paths may arrive wrapped in quotes (e.g. "Copy as path").
            var path = Environment.ExpandEnvironmentVariables(item.Path).Trim('"');
            if (item.Kind == DockItemKind.Link)
            {
                // Resolved per render rather than stored, so it follows the default browser.
                return ProtocolIcon(path) is { } icon ? FromIconFile(icon, size) : null;
            }

            if (item.Kind == DockItemKind.App) path = AppNames.ShellPath(path);
            if (AppNames.IsShellName(path))
            {
                // Asked first because the image lists give packaged apps a small, padded icon.
                return FromShellItem(path.Trim(), size) ?? FromShell(path.Trim(), size);
            }

            if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                var iconFile = ReadUrlIcon(path);
                if (iconFile != null)
                {
                    var bmp = FromIconFile(iconFile.Value.File, size, iconFile.Value.Index);
                    if (bmp != null) return bmp;
                }
            }

            // Reading the resource directly scales the best icon; the shell lists pad small icons
            // into the corner of the large sizes.
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                var bmp = FromIconFile(path, size);
                if (bmp != null) return bmp;
            }

            return FromShell(path, size);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Icon file, .url shortcut or other shell item given as an explicit icon path.</summary>
    private static IconBitmap? FromIconPath(string path, int size)
    {
        if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
        {
            var iconFile = ReadUrlIcon(path);
            return iconFile == null ? null : FromIconFile(iconFile.Value.File, size, iconFile.Value.Index);
        }

        return FromIconFile(path, size) ?? (File.Exists(path) ? FromShell(path, size) : null);
    }

    private static (string File, int Index)? ReadUrlIcon(string urlPath) =>
        UrlShortcutFile.Read(urlPath) is { IconFile: { } file } parsed ? (file, parsed.IconIndex) : null;

    /// <summary>Default icon of a URL scheme's handler, e.g. the browser for https; "path,index" or null.</summary>
    private static string? ProtocolIcon(string url)
    {
        var colon = url.IndexOf(':');
        if (colon <= 0) return null;
        var buf = new char[520];
        uint len = (uint)buf.Length;
        fixed (char* p = buf)
        {
            if (AssocQueryStringW(AssocfIsProtocol, AssocstrDefaultIcon, url[..colon], null, p, &len) != 0) return null;
        }

        return new string(buf, 0, (int)Math.Max(0, len - 1));
    }

    private static IconBitmap? FromIconFile(string file, int size, int index = 0)
    {
        // "path,index" form used by Windows resources.
        var comma = file.LastIndexOf(',');
        if (comma > 0 && int.TryParse(file[(comma + 1)..], out var parsed) && !File.Exists(file))
        {
            index = parsed;
            file = file[..comma];
        }

        if (!File.Exists(file)) return null;

        var icons = new nint[1];
        var ids = new uint[1];
        uint n;
        fixed (nint* pIcons = icons)
        fixed (uint* pIds = ids)
        {
            n = PrivateExtractIconsW(file, index, size, size, pIcons, pIds, 1, 0);
        }

        if (n == 0 || n == uint.MaxValue || icons[0] == 0) return null;
        try { return ToBitmap(icons[0]); }
        finally { DestroyIcon(icons[0]); }
    }

    private static IconBitmap? FromShell(string path, int size, int? forceList = null)
    {
        var info = new ShFileInfo();
        if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            // Parsing names (shell:::{GUID}, shell:AppsFolder\...) are not file paths; go through a PIDL.
            void* pidl;
            if (SHParseDisplayName(path, 0, &pidl, 0, null) != 0 || pidl == null) return null;
            try
            {
                if (SHGetFileInfoPidl(pidl, 0, ref info, (uint)sizeof(ShFileInfo), SHGFI_SYSICONINDEX | SHGFI_PIDL) == 0) return null;
            }
            finally
            {
                CoTaskMemFree(pidl);
            }
        }
        else if (SHGetFileInfoW(path, 0, ref info, (uint)sizeof(ShFileInfo), SHGFI_SYSICONINDEX) == 0)
        {
            return null;
        }


        // 0=32px, 2=48px, 4=256px. Pick the smallest list that is not smaller than requested.
        var list = forceList ?? (size <= 32 ? 0 : size <= 48 ? 2 : 4);
        var iid = IidImageList;
        if (SHGetImageList(list, ref iid, out var pList) != 0 || pList == null) return null;

        try
        {
            // IImageList::GetIcon is vtable slot 10 (IUnknown 0-2, then Add..Remove 3-9).
            var vtbl = *(nint**)pList;
            var getIcon = (delegate* unmanaged[Stdcall]<void*, int, int, nint*, int>)vtbl[10];
            nint hIcon;
            if (getIcon(pList, info.iIcon, ILD_TRANSPARENT, &hIcon) != 0 || hIcon == 0) return null;
            IconBitmap? bmp;
            try { bmp = ToBitmap(hIcon); }
            finally { DestroyIcon(hIcon); }

            // Icons that only exist in small sizes are drawn into a corner of the 256 px list.
            if (list == 4 && bmp != null && OnlyTopLeftOpaque(bmp, 48)) return FromShell(path, size, 2);
            return bmp;
        }
        finally
        {
            ((delegate* unmanaged[Stdcall]<void*, uint>)(*(nint**)pList)[2])(pList);
        }
    }

    private static bool OnlyTopLeftOpaque(IconBitmap bmp, int corner)
    {
        if (bmp.Width <= corner || bmp.Height <= corner) return false;
        for (var y = 0; y < bmp.Height; y++)
        {
            for (var x = y < corner ? corner : 0; x < bmp.Width; x++)
            {
                if (bmp.Pixels[(y * bmp.Width + x) * 4 + 3] != 0) return false;
            }
        }

        return true;
    }

    /// <summary>The shell's own rendering of an item at the requested size; null when it has none.</summary>
    private static IconBitmap? FromShellItem(string path, int size)
    {
        var factory = ShellAppCatalog.CreateShellItem(path, IidShellItemImageFactory);
        if (factory == null) return null;
        try
        {
            nint hbm;
            // IShellItemImageFactory::GetImage = slot 3; the SIZE argument travels by value in one 64-bit register.
            var getImage = (delegate* unmanaged[Stdcall]<void*, long, int, nint*, int>)(*(nint**)factory)[3];
            if (getImage(factory, ((long)size << 32) | (uint)size, SiigbfIconOnly, &hbm) != 0 || hbm == 0) return null;
            try
            {
                // The pixels already carry straight alpha.
                var bmp = ReadBitmap(hbm, 0);
                return bmp != null && HasAlpha(bmp.Pixels) ? bmp : null;
            }
            finally
            {
                DeleteObject(hbm);
            }
        }
        finally
        {
            Win32ShortcutResolver.Release(factory);
        }
    }

    private static IconBitmap? ToBitmap(nint hIcon)
    {
        if (!GetIconInfo(hIcon, out var ii)) return null;
        try
        {
            return ii.hbmColor == 0 ? null : ReadBitmap(ii.hbmColor, ii.hbmMask);
        }
        finally
        {
            if (ii.hbmColor != 0) DeleteObject(ii.hbmColor);
            if (ii.hbmMask != 0) DeleteObject(ii.hbmMask);
        }
    }

    /// <summary>Top-down BGRA pixels of a bitmap; the caller keeps ownership of both handles.</summary>
    private static IconBitmap? ReadBitmap(nint hbmColor, nint hbmMask)
    {
        var bm = new Bitmap();
        GetObjectW(hbmColor, sizeof(Bitmap), &bm);
        int w = bm.bmWidth, h = bm.bmHeight;
        if (w <= 0 || h <= 0) return null;

        var pixels = new byte[w * h * 4];
        var hdc = GetDC(0);
        try
        {
            var bi = new BitmapInfoHeader
            {
                biSize = (uint)sizeof(BitmapInfoHeader), biWidth = w, biHeight = -h, // top-down
                biPlanes = 1, biBitCount = 32,
            };
            fixed (byte* p = pixels)
            {
                GetDIBits(hdc, hbmColor, 0, (uint)h, p, &bi, 0);
            }

            // Icons without an alpha channel carry transparency in the monochrome mask.
            if (!HasAlpha(pixels) && hbmMask != 0)
            {
                var mask = new byte[w * h * 4];
                fixed (byte* p = mask)
                {
                    GetDIBits(hdc, hbmMask, 0, (uint)h, p, &bi, 0);
                }

                for (var i = 0; i < pixels.Length; i += 4)
                    pixels[i + 3] = (byte)(mask[i] == 0 ? 255 : 0);
            }
        }
        finally
        {
            ReleaseDC(0, hdc);
        }

        return new IconBitmap { Width = w, Height = h, Pixels = pixels };
    }

    private static bool HasAlpha(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 0) return true;
        }

        return false;
    }

    // ---- Win32 ----

    private const uint SHGFI_SYSICONINDEX = 0x4000;
    private const uint SHGFI_PIDL = 0x8;

    [LibraryImport("shell32.dll", EntryPoint = "SHGetFileInfoW")]
    private static partial nint SHGetFileInfoPidl(void* pidl, uint attrs, ref ShFileInfo info, uint cb, uint flags);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint bindCtx, void** pidl, uint attrsIn, uint* attrsOut);

    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(void* p);
    private const int ILD_TRANSPARENT = 1;
    private static readonly Guid IidImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");
    private static readonly Guid IidShellItemImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    private const int SiigbfIconOnly = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        public int fIcon;
        public uint xHotspot, yHotspot;
        public nint hbmMask, hbmColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bitmap
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public nint bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint biSize;
        public int biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public uint biCompression, biSizeImage;
        public int biXPelsPerMeter, biYPelsPerMeter;
        public uint biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShFileInfo
    {
        public nint hIcon;
        public int iIcon;
        public uint dwAttributes;
        public fixed ushort szDisplayName[260]; // ushort, not char: keeps the struct blittable for LibraryImport
        public fixed ushort szTypeName[80];
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint PrivateExtractIconsW(string file, int index, int cx, int cy,
        nint* icons, uint* ids, uint count, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint hIcon);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetIconInfo(nint hIcon, out IconInfo info);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint hwnd, nint hdc);

    [LibraryImport("gdi32.dll")]
    private static partial int GetObjectW(nint h, int cb, void* p);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(nint hdc, nint hbm, uint start, uint lines, void* bits,
        BitmapInfoHeader* bmi, uint usage);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint h);

    private const uint AssocfIsProtocol = 0x1000;
    private const int AssocstrDefaultIcon = 15;

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int AssocQueryStringW(uint flags, int str, string assoc, string? extra, char* output, uint* len);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SHGetFileInfoW(string path, uint attrs, ref ShFileInfo info, uint cb, uint flags);

    [LibraryImport("shell32.dll")]
    private static partial int SHGetImageList(int list, ref Guid iid, out void* ppv);
}
