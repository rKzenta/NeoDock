using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Reads packaged apps from the shell's virtual Applications folder (<c>shell:AppsFolder</c>), calling the shell
/// interfaces by vtable slot like <see cref="Win32ShortcutResolver"/>.
/// </summary>
public sealed unsafe partial class ShellAppCatalog : IAppCatalog
{
    private const uint SigdnNormalDisplay = 0;
    private const uint SigdnParentRelativeParsing = 0x80018001;
    // HostEnvironment of a packaged desktop app; UWP apps report 1 and cannot be elevated.
    private const uint HostEnvironmentDesktop = 2;

    private static readonly Guid IidShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");
    private static readonly Guid IidShellItem2 = new("7e9fb0d3-919f-4307-ab2e-9b1860310c93");
    private static readonly Guid IidEnumShellItems = new("70629033-e363-4a28-a567-0db78006e6d7");
    private static readonly Guid BhidEnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");

    // System.AppUserModel.HostEnvironment
    private static readonly Guid HostEnvironmentFormat = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    private const uint HostEnvironmentProperty = 14;

    public IReadOnlyList<InstalledApp> List()
    {
        var apps = new List<InstalledApp>();
        var folder = CreateShellItem("shell:AppsFolder", IidShellItem);
        if (folder == null) return apps;

        void* items = null;
        try
        {
            var handler = BhidEnumItems;
            var iid = IidEnumShellItems;
            // IShellItem::BindToHandler = slot 3.
            var bind = (delegate* unmanaged[Stdcall]<void*, void*, Guid*, Guid*, void**, int>)(*(nint**)folder)[3];
            if (bind(folder, null, &handler, &iid, &items) != 0 || items == null) return apps;

            // IEnumShellItems::Next = slot 3.
            var next = (delegate* unmanaged[Stdcall]<void*, uint, void**, uint*, int>)(*(nint**)items)[3];
            while (true)
            {
                void* item;
                uint fetched;
                if (next(items, 1, &item, &fetched) != 0 || fetched != 1) break;
                try
                {
                    if (GetName(item, SigdnParentRelativeParsing) is { } id && AppNames.IsPackagedId(id))
                        apps.Add(new InstalledApp(GetName(item, SigdnNormalDisplay) ?? id, AppNames.Prefix + id));
                }
                finally
                {
                    Win32ShortcutResolver.Release(item);
                }
            }
        }
        finally
        {
            Win32ShortcutResolver.Release(items);
            Win32ShortcutResolver.Release(folder);
        }

        // Ordinal: the app runs with InvariantGlobalization.
        apps.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        return apps;
    }

    public bool CanElevate(string path)
    {
        if (AppNames.PackagedId(path) is not { } id) return false;
        var item = CreateShellItem(AppNames.Prefix + id, IidShellItem2);
        if (item == null) return false;
        try
        {
            var key = new PropertyKey { FormatId = HostEnvironmentFormat, PropertyId = HostEnvironmentProperty };
            uint value;
            // IShellItem2::GetUInt32 = slot 18.
            var getUInt32 = (delegate* unmanaged[Stdcall]<void*, PropertyKey*, uint*, int>)(*(nint**)item)[18];
            return getUInt32(item, &key, &value) == 0 && value == HostEnvironmentDesktop;
        }
        finally
        {
            Win32ShortcutResolver.Release(item);
        }
    }

    /// <summary>The requested interface of a shell object, to be released by the caller; null when there is none.</summary>
    internal static void* CreateShellItem(string name, Guid iid)
    {
        // S_FALSE / RPC_E_CHANGED_MODE just mean COM is already set up.
        CoInitializeEx(0, 2);
        void* item;
        return SHCreateItemFromParsingName(name, 0, &iid, &item) == 0 ? item : null;
    }

    private static string? GetName(void* item, uint sigdn)
    {
        char* name;
        // IShellItem::GetDisplayName = slot 5.
        var getDisplayName = (delegate* unmanaged[Stdcall]<void*, uint, char**, int>)(*(nint**)item)[5];
        if (getDisplayName(item, sigdn, &name) != 0 || name == null) return null;
        try { return new string(name); }
        finally { CoTaskMemFree(name); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(void* p);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindCtx, Guid* iid, void** result);
}
