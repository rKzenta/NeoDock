namespace NeoDock.Core.Platform;

/// <summary>
/// Resolves an icon for a dock item as a raw 32-bit BGRA bitmap, decoupled from any
/// particular UI toolkit so <see cref="NeoDock.Core"/> stays platform/UI agnostic.
/// </summary>
public interface IIconProvider
{
    /// <summary>
    /// Returns a decoded icon bitmap for the given item, or null if none could be resolved.
    /// </summary>
    IconBitmap? GetIcon(DockItem item, int sizePx);

    /// <summary>Number of icons stored in an icon resource file (.exe, .dll, .icl, .ico); 0 if none or unreadable.</summary>
    int CountIcons(string file);

    /// <summary>One icon of a resource file by ordinal, as used in the "path,index" icon-path form.</summary>
    IconBitmap? GetIcon(string file, int index, int sizePx);
}

/// <summary>Raw decoded bitmap: tightly packed, premultiplied-free 32bpp BGRA rows, top-down.</summary>
public sealed class IconBitmap
{
    public required int Width { get; init; }
    public required int Height { get; init; }

    /// <summary>Length == Width * Height * 4, BGRA byte order.</summary>
    public required byte[] Pixels { get; init; }
}
