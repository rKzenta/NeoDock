using System.Diagnostics;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Launches a dock item through the shell. UseShellExecute defers resolution (file association,
/// URL protocol handling, folders, <c>shell:</c> names) to the shell; only programs get arguments,
/// a working directory and the elevation verb.
/// </summary>
public sealed class ShellLauncher : ILauncher
{
    public void Launch(DockItem item)
    {
        // Paths may arrive wrapped in quotes (e.g. "Copy as path"); raw shortcut targets may use %VARS%.
        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.ExpandEnvironmentVariables(item.Path.Trim('"')),
            UseShellExecute = true,
        };

        if (item.Kind == DockItemKind.Program)
        {
            if (!string.IsNullOrEmpty(item.Arguments))
            {
                startInfo.Arguments = item.Arguments;
            }

            if (!string.IsNullOrEmpty(item.WorkingDirectory))
            {
                startInfo.WorkingDirectory = Environment.ExpandEnvironmentVariables(item.WorkingDirectory);
            }

            if (item.RunAsAdmin)
            {
                startInfo.Verb = "runas";
            }
        }

        Process.Start(startInfo);
    }
}
