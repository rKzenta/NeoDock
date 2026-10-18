using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>Reserves a screen edge through the shell AppBar API (SHAppBarMessage).</summary>
public sealed partial class AppBarReserver : IScreenReserver
{
    private const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3;

    private readonly HashSet<nint> _registered = [];

    public Rect Reserve(IntPtr windowHandle, Edge edge, Rect monitorRect, int thicknessPx)
    {
        var data = new AppBarData { cbSize = (uint)Unsafe.SizeOf<AppBarData>(), hWnd = windowHandle };
        if (_registered.Add(windowHandle)) SHAppBarMessage(ABM_NEW, ref data);

        data.uEdge = edge switch { Edge.Left => 0u, Edge.Top => 1u, Edge.Right => 2u, _ => 3u };
        var l = (int)monitorRect.X;
        var t = (int)monitorRect.Y;
        var r = (int)(monitorRect.X + monitorRect.Width);
        var b = (int)(monitorRect.Y + monitorRect.Height);
        data.rc = new RectI { left = l, top = t, right = r, bottom = b };
        SHAppBarMessage(ABM_QUERYPOS, ref data);

        // QUERYPOS may have shrunk the rect to avoid other bars; re-apply our thickness on that edge.
        switch (edge)
        {
            case Edge.Left: data.rc.right = data.rc.left + thicknessPx; break;
            case Edge.Right: data.rc.left = data.rc.right - thicknessPx; break;
            case Edge.Top: data.rc.bottom = data.rc.top + thicknessPx; break;
            default: data.rc.top = data.rc.bottom - thicknessPx; break;
        }

        SHAppBarMessage(ABM_SETPOS, ref data);
        return new Rect(data.rc.left, data.rc.top, data.rc.right - data.rc.left, data.rc.bottom - data.rc.top);
    }

    public void Release(IntPtr windowHandle)
    {
        if (!_registered.Remove(windowHandle)) return;
        var data = new AppBarData { cbSize = (uint)Unsafe.SizeOf<AppBarData>(), hWnd = windowHandle };
        SHAppBarMessage(ABM_REMOVE, ref data);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectI { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint cbSize;
        public nint hWnd;
        public uint uCallbackMessage, uEdge;
        public RectI rc;
        public nint lParam;
    }

    [LibraryImport("shell32.dll")]
    private static partial nuint SHAppBarMessage(uint msg, ref AppBarData data);
}
