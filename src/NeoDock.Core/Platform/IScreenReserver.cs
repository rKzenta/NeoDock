namespace NeoDock.Core.Platform;

/// <summary>
/// Reserves/releases a strip of screen real-estate along a monitor edge (Win32 AppBar
/// on Windows), so other windows/the taskbar don't overlap a docked, non-auto-hidden dock.
/// </summary>
public interface IScreenReserver
{
    /// <summary>
    /// Registers window <paramref name="windowHandle"/> as an app bar reserving
    /// <paramref name="thicknessPx"/> along <paramref name="edge"/> of the monitor containing
    /// <paramref name="monitorRect"/> (virtual-desktop coordinates). Returns the rectangle the
    /// window should occupy.
    /// </summary>
    Rect Reserve(IntPtr windowHandle, Edge edge, Rect monitorRect, int thicknessPx);

    void Release(IntPtr windowHandle);
}

public readonly record struct Rect(double X, double Y, double Width, double Height);
