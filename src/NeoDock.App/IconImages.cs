using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.App;

/// <summary>Turns a dock item into an Avalonia image; shared by the dock and the settings pages.</summary>
internal static class IconImages
{
    /// <summary>An explicit image-file icon wins, otherwise the shell icon of the item.</summary>
    public static IImage? Load(IIconProvider icons, DockItem item, int size)
    {
        if (TryLoadImageFile(item.IconPath, out var file)) return file;
        var icon = icons.GetIcon(item, size);
        return icon == null ? null : ToAvalonia(icon);
    }

    public static bool TryLoadImageFile(string? path, out Bitmap? bitmap)
    {
        bitmap = null;
        if (string.IsNullOrWhiteSpace(path)) return false;
        var expanded = Environment.ExpandEnvironmentVariables(path).Trim('"');
        var ext = System.IO.Path.GetExtension(expanded).ToLowerInvariant();
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp") || !System.IO.File.Exists(expanded)) return false;
        try
        {
            bitmap = new Bitmap(expanded);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static WriteableBitmap ToAvalonia(IconBitmap icon)
    {
        var bmp = new WriteableBitmap(new PixelSize(icon.Width, icon.Height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Unpremul);
        using var fb = bmp.Lock();
        System.Runtime.InteropServices.Marshal.Copy(icon.Pixels, 0, fb.Address, icon.Pixels.Length);
        return bmp;
    }
}
