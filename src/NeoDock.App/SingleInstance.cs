using NeoDock.Platform.Windows;

namespace NeoDock.App;

/// <summary>One NeoDock per user session; a later launch asks the running one to open its settings and exits.</summary>
internal static class SingleInstance
{
    private static Mutex? _mutex;
    private static EventWaitHandle? _showSettings;
    private static RegisteredWaitHandle? _registration;

    /// <summary>True for the first instance; otherwise the running instance was signalled.</summary>
    public static bool TryAcquire()
    {
        _mutex = new Mutex(true, @"Local\NeoDock.Instance", out var first);
        _showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NeoDock.ShowSettings");
        if (first) return true;

        NativeWindow.AllowAnyForeground();
        _showSettings.Set();
        return false;
    }

    /// <summary>Runs <paramref name="onRequest"/> on a pool thread each time another launch signals this instance.</summary>
    public static void Listen(Action onRequest)
    {
        if (_showSettings == null) return;
        _registration = ThreadPool.RegisterWaitForSingleObject(_showSettings, (_, _) => onRequest(), null, Timeout.Infinite, false);
    }
}
