using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace NeoDock.App;

/// <summary>The application icon, embedded as an Avalonia resource (<c>Assets/NeoDock.ico</c>).</summary>
internal static class AppIcon
{
    private static readonly Uri Source = new("avares://NeoDock/Assets/NeoDock.ico");
    private static Bitmap? _bitmap;

    /// <summary>Null if the embedded icon cannot be decoded; callers then simply show nothing.</summary>
    public static Bitmap? Load()
    {
        if (_bitmap != null) return _bitmap;
        try
        {
            using var stream = AssetLoader.Open(Source);
            return _bitmap = new Bitmap(stream);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"App icon could not be loaded: {ex.Message}");
            return null;
        }
    }
}
