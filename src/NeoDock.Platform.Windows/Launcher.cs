using System.Diagnostics;
using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Launches a dock item through the shell. UseShellExecute defers resolution (file association,
/// URL protocol handling, folders, <c>shell:</c> names) to the shell; only programs and apps get arguments
/// and the elevation verb, and only programs a working directory and the <c>runasuser</c> verb. A packaged app
/// started with arguments goes through the application activation manager, which can hand them over.
/// </summary>
public sealed unsafe partial class ShellLauncher(IAppCatalog apps) : ILauncher
{
    private static readonly Guid ClsidApplicationActivationManager = new("45BA127D-10A8-46EA-8AB7-56EA9078943C");
    private static readonly Guid IidApplicationActivationManager = new("2e941141-7f97-4756-ba1d-9decde894a3d");

    public void Launch(DockItem item)
    {
        // Paths may arrive wrapped in quotes (e.g. "Copy as path"); raw shortcut targets may use %VARS%.
        var path = Environment.ExpandEnvironmentVariables(item.Path.Trim('"'));
        if (item.Kind == DockItemKind.App) path = AppNames.ShellPath(path);
        // The shell expands arguments only when it runs a .lnk itself, so raw shortcut arguments need it here.
        var arguments = Environment.ExpandEnvironmentVariables(item.Arguments ?? "");
        var startInfo = new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
        };

        if (item.Kind == DockItemKind.App)
        {
            // A leftover RunAsAdmin is ignored for apps that Windows cannot elevate.
            var elevate = item.RunAsAdmin && apps.CanElevate(path);
            if (!elevate && !string.IsNullOrEmpty(arguments) && AppNames.PackagedId(path) is { } appId)
            {
                ActivateApp(appId, arguments);
                return;
            }

            if (elevate)
            {
                startInfo.Verb = "runas";
            }

            if (!string.IsNullOrEmpty(arguments))
            {
                startInfo.Arguments = arguments;
            }
        }
        else if (item.Kind == DockItemKind.Program)
        {
            if (!string.IsNullOrEmpty(arguments))
            {
                startInfo.Arguments = arguments;
            }

            if (!string.IsNullOrEmpty(item.WorkingDirectory))
            {
                startInfo.WorkingDirectory = Environment.ExpandEnvironmentVariables(item.WorkingDirectory);
            }

            if (item.RunAsDifferentUser && Shortcuts.CanRunAsDifferentUser(path))
            {
                startInfo.Verb = "runasuser";
                // The other account may have no access to NeoDock's own folder, which would be inherited otherwise.
                if (string.IsNullOrEmpty(startInfo.WorkingDirectory))
                {
                    startInfo.WorkingDirectory = (Path.IsPathFullyQualified(path) ? Path.GetDirectoryName(path) : null)
                                                 ?? Environment.SystemDirectory;
                }

                StartInBackground(startInfo);
                return;
            }

            if (item.RunAsAdmin)
            {
                startInfo.Verb = "runas";
            }
        }

        Process.Start(startInfo);
    }

    /// <summary>
    /// The credential prompt blocks the call until it is answered, so it gets its own STA thread instead of freezing the dock.
    /// </summary>
    private static void StartInBackground(ProcessStartInfo startInfo)
    {
        // Lets the shell show the prompt and explain failures such as a missing right or a disabled service.
        startInfo.ErrorDialog = true;
        var thread = new Thread(() =>
        {
            try
            {
                using var process = Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                // Includes the user cancelling the prompt.
                Trace.WriteLine($"Launch as a different user failed for '{startInfo.FileName}': {ex.Message}");
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private static void ActivateApp(string appId, string arguments)
    {
        // S_FALSE / RPC_E_CHANGED_MODE just mean COM is already set up.
        CoInitializeEx(0, 2);

        var clsid = ClsidApplicationActivationManager;
        var iid = IidApplicationActivationManager;
        void* manager;
        // In-process (context 1), as recommended for a long-lived caller.
        Marshal.ThrowExceptionForHR(CoCreateInstance(&clsid, 0, 1, &iid, &manager));
        try
        {
            // Lets the app come to the front although the dock never takes the focus; failure is harmless.
            CoAllowSetForegroundWindow(manager, 0);

            // IApplicationActivationManager::ActivateApplication = slot 3.
            var activate = (delegate* unmanaged[Stdcall]<void*, char*, char*, int, uint*, int>)(*(nint**)manager)[3];
            uint processId;
            fixed (char* id = appId)
            fixed (char* args = arguments)
            {
                Marshal.ThrowExceptionForHR(activate(manager, id, args, 0, &processId));
            }
        }
        finally
        {
            Win32ShortcutResolver.Release(manager);
        }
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

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, void** result);

    [LibraryImport("ole32.dll")]
    private static partial int CoAllowSetForegroundWindow(void* unknown, nint reserved);
}
