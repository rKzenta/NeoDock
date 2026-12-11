using System.Diagnostics;
using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Launches a dock item through the shell. UseShellExecute defers resolution (file association,
/// URL protocol handling, folders, <c>shell:</c> names) to the shell; only programs get arguments,
/// a working directory and the elevation verb.
/// </summary>
public sealed partial class ShellLauncher : ILauncher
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

    public void OpenUrl(string url) => Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });

    /// <summary>
    /// Selects the entry through the shell (reuses an Explorer window already showing that folder);
    /// falls back to <c>explorer.exe /select</c> when the shell call is unavailable on this thread.
    /// </summary>
    public bool Reveal(string path)
    {
        try
        {
            if (SHParseDisplayName(path, 0, out var pidl, 0, out _) == 0 && pidl != 0)
            {
                try
                {
                    // With no children given the folder PIDL itself is the item that gets selected in its parent.
                    if (SHOpenFolderAndSelectItems(pidl, 0, 0, 0) == 0) return true;
                }
                finally
                {
                    CoTaskMemFree(pidl);
                }
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = false });
            return true;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Reveal failed for '{path}': {ex.Message}");
            return false;
        }
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint bindingContext, out nint pidl, uint attributes, out uint attributesOut);

    [LibraryImport("shell32.dll")]
    private static partial int SHOpenFolderAndSelectItems(nint pidlFolder, uint count, nint children, uint flags);

    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(nint pointer);
}
