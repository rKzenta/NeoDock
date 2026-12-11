using System.Runtime.InteropServices;

namespace NeoDock.Platform.Windows;

public static partial class NativeWindow
{
    private const uint SWP_NOSIZE = 0x1, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

    /// <summary>
    /// Moves a window to exact virtual-desktop pixels. Used instead of Avalonia's Position,
    /// which ends up pulling reserved (app bar) windows back into the monitor work area.
    /// </summary>
    public static void Move(nint hwnd, int x, int y) =>
        SetWindowPos(hwnd, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

    private const uint SWP_NOMOVE = 0x2;
    private static readonly nint HWND_BOTTOM = 1, HWND_TOPMOST = -1;

    /// <summary>Global pointer position in virtual-desktop pixels (works while another window covers the dock).</summary>
    public static bool TryGetCursor(out int x, out int y)
    {
        var ok = GetCursorPos(out var p);
        x = p.X;
        y = p.Y;
        return ok;
    }

    public static void Raise(nint hwnd) =>
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    /// <summary>
    /// Drops the window beneath every other top-level window (above the desktop). HWND_BOTTOM also
    /// clears topmost; going through HWND_NOTOPMOST first would flash the dock above normal windows.
    /// </summary>
    public static void Lower(nint hwnd) =>
        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    private const int GWL_EXSTYLE = -20;
    private const int GWLP_HWNDPARENT = -8;
    private const nint WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;

    public static bool IsTopmost(nint hwnd) => (GetWindowLongPtrW(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;

    /// <summary>
    /// Clicks no longer activate the window, so Windows cannot raise it behind our back. Avalonia hides
    /// the taskbar button by parenting every window to one shared hidden owner, and owned windows of the
    /// same owner change z-order together; dropping the owner and using WS_EX_TOOLWINDOW keeps the
    /// button hidden while letting each dock be raised alone.
    /// </summary>
    public static void MakeDockWindow(nint hwnd)
    {
        SetWindowLongPtrW(hwnd, GWLP_HWNDPARENT, 0);
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE,
            GetWindowLongPtrW(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
    }

    /// <summary>A purely visual overlay: never activated, no taskbar button, and the mouse passes through it.</summary>
    public static void MakeOverlayWindow(nint hwnd)
    {
        SetWindowLongPtrW(hwnd, GWLP_HWNDPARENT, 0);
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE,
            GetWindowLongPtrW(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_LAYERED);
    }

    /// <summary>
    /// Activating a window (a dock, or a menu popup owned by it) makes it the owner of a "Default IME"
    /// window, and an owner with that window silently ignores HWND_TOPMOST: SetWindowPos succeeds but the
    /// dock never comes to the front again. Call before any window is shown; costs CJK IME input only.
    /// </summary>
    public static void DisableImeForThread() => ImmDisableIME(0);

    /// <summary>
    /// Primary language id of the Windows display language (0x19 = Russian). The app runs with invariant
    /// globalization, so <c>CultureInfo.CurrentUICulture</c> cannot be used for this.
    /// </summary>
    public static int GetUserUiPrimaryLanguage() => GetUserDefaultUILanguage() & 0x3FF;

    [LibraryImport("kernel32.dll")]
    private static partial ushort GetUserDefaultUILanguage();

    /// <summary>Called by a second instance so the running one may bring its window to the front.</summary>
    public static void AllowAnyForeground() => AllowSetForegroundWindow(-1);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);

    [LibraryImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ImmDisableIME(uint threadId);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowLongPtrW(nint hwnd, int index);

    [LibraryImport("user32.dll")]
    private static partial nint SetWindowLongPtrW(nint hwnd, int index, nint value);

    public static bool IsMouseButtonDown() =>
        (((ushort)GetAsyncKeyState(0x01) | (ushort)GetAsyncKeyState(0x02) | (ushort)GetAsyncKeyState(0x04)) & 0x8000) != 0;

    /// <summary>True when the top-level window under the point belongs to this process.</summary>
    public static bool IsOwnWindowAt(int x, int y)
    {
        var hwnd = WindowFromPoint(new Pt { X = x, Y = y });
        if (hwnd == 0) return false;
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    /// <summary>
    /// True when the foreground window (not ours, not the desktop, not maximized) covers the given
    /// monitor rectangle: a fullscreen game or video. Such apps often hide the cursor yet keep moving it
    /// along the screen edge, which must not reveal a dock.
    /// </summary>
    public static bool IsFullscreenAppOn(int left, int top, int right, int bottom)
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0 || IsZoomed(hwnd)) return false;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == (uint)Environment.ProcessId) return false;
        if (!GetWindowRect(hwnd, out var r)) return false;
        if (r.L > left || r.T > top || r.R < right || r.B < bottom) return false;

        Span<ushort> buf = stackalloc ushort[32];
        var n = GetClassNameW(hwnd, buf, buf.Length);
        var cls = MemoryMarshal.Cast<ushort, char>(buf[..n]);
        return !cls.SequenceEqual("Progman") && !cls.SequenceEqual("WorkerW");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Pt { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rc { public int L, T, R, B; }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hwnd, out Rc r);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(nint hwnd, Span<ushort> buffer, int max);

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int vKey);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Pt p);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Pt p);

    /// <summary>GDI device name (e.g. \\.\DISPLAY2) of a monitor; stable across enumeration order changes.</summary>
    public static string? GetMonitorDeviceName(nint hmonitor)
    {
        var info = new MonitorInfoEx { cbSize = (uint)System.Runtime.CompilerServices.Unsafe.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfoW(hmonitor, ref info)) return null;
        ReadOnlySpan<char> name = MemoryMarshal.Cast<ushort, char>(info.szDevice);
        var end = name.IndexOf('\0');
        return (end < 0 ? name : name[..end]).ToString();
    }

    [System.Runtime.CompilerServices.InlineArray(32)]
    private struct DeviceName { private ushort _c; } // ushort, not char: a char field makes the marshaller copy the struct field-by-field

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfoEx
    {
        public uint cbSize;
        public int l1, t1, r1, b1, l2, t2, r2, b2;
        public uint flags;
        public DeviceName szDevice;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint hmonitor, ref MonitorInfoEx info);
}
