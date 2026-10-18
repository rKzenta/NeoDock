using System.Diagnostics;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Launches a dock item's target via the shell. Works uniformly for .exe, .lnk, and .url
/// targets because UseShellExecute defers resolution (shortcut following, URL protocol
/// handling, file association) to the shell — no IShellLink/COM interop required.
/// </summary>
public sealed class ShellLauncher : ILauncher
{
    public void Launch(DockItem item)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = item.Path.Trim('"'),
            UseShellExecute = true,
        };

        if (!string.IsNullOrEmpty(item.Arguments))
        {
            startInfo.Arguments = item.Arguments;
        }

        if (!string.IsNullOrEmpty(item.WorkingDirectory))
        {
            startInfo.WorkingDirectory = item.WorkingDirectory;
        }

        Process.Start(startInfo);
    }
}
