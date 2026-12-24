using System.Runtime.InteropServices;
using NeoDock.Core;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// Turns .lnk and .url files into standalone items. Shell links are read through IShellLinkW called by
/// vtable slot (like the image list in <see cref="Win32IconProvider"/>), so no COM interop classes are
/// needed under NativeAOT.
/// </summary>
public sealed unsafe partial class Win32ShortcutResolver : IShortcutResolver
{
    private const int BufferChars = 1024;
    private const int SlgpRawPath = 4;
    private const uint SldfRunAsUser = 0x2000;
    private const uint SigdnDesktopAbsoluteParsing = 0x80028000;
    private const uint SigdnNormalDisplay = 0;

    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");
    private static readonly Guid IidShellLinkW = new("000214F9-0000-0000-C000-000000000046");
    private static readonly Guid IidPersistFile = new("0000010B-0000-0000-C000-000000000046");
    private static readonly Guid IidShellLinkDataList = new("45E2B4AE-B1C3-11D0-B92F-00A0C90312E1");

    public DockItem? Resolve(string shortcutPath)
    {
        try
        {
            var path = Environment.ExpandEnvironmentVariables(shortcutPath).Trim('"');
            if (!File.Exists(path)) return null;
            if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ResolveLnk(path, allowNestedUrl: true);
            if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return ResolveUrl(path);
        }
        catch
        {
            // An unreadable shortcut is reported as "not resolvable"; the caller keeps the original item.
        }

        return null;
    }

    public IReadOnlyList<DockItem> ResolveShellItems(byte[] idListArray)
    {
        var items = new List<DockItem>();
        try
        {
            CoInitializeEx(0, 2);

            // CIDA: uint count; uint offsets[count + 1]. offsets[0] is the parent PIDL, the rest are children
            // relative to it. Another process wrote it, so nothing is read before it is known to lie in the buffer.
            long length = idListArray.Length;
            if (length < 8) return items;
            fixed (byte* data = idListArray)
            {
                var count = *(uint*)data;
                if (count < 1 || 4 + 4 * ((long)count + 1) > length) return items;
                var offsets = (uint*)(data + 4);
                if (!IsIdList(data, length, offsets[0])) return items;

                for (long i = 1; i <= count; i++)
                {
                    if (!IsIdList(data, length, offsets[i])) continue;
                    var pidl = ILCombine(data + offsets[0], data + offsets[i]);
                    if (pidl == null) continue;
                    try
                    {
                        if (ShellItem(pidl, null, null) is { } item) items.Add(item);
                    }
                    finally
                    {
                        CoTaskMemFree(pidl);
                    }
                }
            }
        }
        catch
        {
            // Whatever could be read so far is returned.
        }

        return items;
    }

    /// <summary>Whether a whole ID list (size-prefixed entries ending with a zero size) fits in the buffer at <paramref name="offset"/>.</summary>
    private static bool IsIdList(byte* data, long length, long offset)
    {
        while (offset + 2 <= length)
        {
            var cb = data[offset] | (data[offset + 1] << 8);
            if (cb == 0) return true;
            if (cb < 2 || offset + cb > length) return false;
            offset += cb;
        }

        return false;
    }

    /// <summary>The item for a shell object; null when the shell cannot name it. A null label means its display name.</summary>
    private static DockItem? ShellItem(void* pidl, string? label, string? icon)
    {
        if (NameFromIdList(pidl, SigdnDesktopAbsoluteParsing) is not { } name) return null;

        var kind = DockItemKind.File;
        string path;
        if (AppNames.PackagedId(name) is { } id)
        {
            kind = DockItemKind.App;
            path = AppNames.Prefix + id;
        }
        else if (name.StartsWith("::", StringComparison.Ordinal))
        {
            path = "shell:" + name;
        }
        else if (System.IO.Path.IsPathFullyQualified(name))
        {
            path = name;
        }
        else
        {
            // A desktop program listed in the Applications folder is named by its bare AppUserModelID.
            path = Parses(AppNames.Prefix + name) ? AppNames.Prefix + name : name;
        }

        return new DockItem
        {
            Kind = kind,
            Label = label ?? NameFromIdList(pidl, SigdnNormalDisplay) ?? name,
            Path = path,
            IconPath = icon,
        };
    }

    private static bool Parses(string name)
    {
        void* pidl;
        if (SHParseDisplayName(name, 0, &pidl, 0, null) != 0 || pidl == null) return false;
        CoTaskMemFree(pidl);
        return true;
    }

    private static DockItem? ResolveUrl(string path)
    {
        if (UrlShortcutFile.Read(path) is not { Url: { Length: > 0 } url } parsed) return null;
        var label = System.IO.Path.GetFileNameWithoutExtension(path);

        if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            return new DockItem { Kind = DockItemKind.File, Label = label, Path = uri.LocalPath };
        }

        return new DockItem
        {
            Kind = DockItemKind.Link,
            Label = label,
            Path = url,
            IconPath = parsed.IconFile == null ? null : parsed.IconIndex == 0 ? parsed.IconFile : $"{parsed.IconFile},{parsed.IconIndex}",
        };
    }

    private static DockItem? ResolveLnk(string path, bool allowNestedUrl)
    {
        // STA, like the UI thread; S_FALSE / RPC_E_CHANGED_MODE just mean COM is already set up.
        CoInitializeEx(0, 2);

        var clsid = ClsidShellLink;
        var iid = IidShellLinkW;
        void* link;
        if (CoCreateInstance(&clsid, 0, 1, &iid, &link) != 0 || link == null) return null;

        void* persist = null, dataList = null;
        try
        {
            var iidPersist = IidPersistFile;
            if (QueryInterface(link, &iidPersist, &persist) != 0) return null;
            fixed (char* p = path)
            {
                // IPersistFile::Load = slot 5; mode 0 = STGM_READ.
                if (((delegate* unmanaged[Stdcall]<void*, char*, uint, int>)(*(nint**)persist)[5])(persist, p, 0) != 0) return null;
            }

            // The MSI component can be a data file (WSL's .ico), so it is only a fallback for advertised links.
            var target = GetString(link, 3, SlgpRawPath) ?? ReadMsiTarget(path);
            var arguments = GetString(link, 10);
            var workDir = GetString(link, 8);
            var iconFile = GetIconLocation(link, out var iconIndex);

            var runAsAdmin = false;
            var iidData = IidShellLinkDataList;
            if (QueryInterface(link, &iidData, &dataList) == 0)
            {
                uint flags;
                // IShellLinkDataList::GetFlags = slot 6.
                if (((delegate* unmanaged[Stdcall]<void*, uint*, int>)(*(nint**)dataList)[6])(dataList, &flags) == 0)
                    runAsAdmin = (flags & SldfRunAsUser) != 0;
            }

            var label = System.IO.Path.GetFileNameWithoutExtension(path);
            string? icon = null;
            if (!string.IsNullOrWhiteSpace(iconFile)
                && !(iconIndex == 0 && SamePath(iconFile, target)))
            {
                icon = iconIndex == 0 ? iconFile : $"{iconFile},{iconIndex}";
            }

            if (string.IsNullOrWhiteSpace(target))
            {
                // Control Panel items, Store apps and other targets that are not file-system paths.
                void* pidl;
                // IShellLinkW::GetIDList = slot 4.
                if (((delegate* unmanaged[Stdcall]<void*, void**, int>)(*(nint**)link)[4])(link, &pidl) != 0 || pidl == null) return null;
                try
                {
                    var item = ShellItem(pidl, label, icon);
                    if (item is { Kind: DockItemKind.App })
                    {
                        item.Arguments = Nullable(arguments);
                        item.RunAsAdmin = runAsAdmin;
                    }

                    return item;
                }
                finally
                {
                    CoTaskMemFree(pidl);
                }
            }

            var expanded = Environment.ExpandEnvironmentVariables(target);
            if (allowNestedUrl && expanded.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                return new Win32ShortcutResolver().Resolve(expanded) is { } nested ? Rename(nested, label, icon) : null;

            if (Directory.Exists(expanded) || !Shortcuts.IsExecutable(expanded))
                return new DockItem { Kind = DockItemKind.File, Label = label, Path = target, IconPath = icon };

            return new DockItem
            {
                Kind = DockItemKind.Program,
                Label = label,
                Path = target,
                Arguments = Nullable(arguments),
                WorkingDirectory = Nullable(workDir),
                IconPath = icon,
                RunAsAdmin = runAsAdmin,
            };
        }
        finally
        {
            Release(dataList);
            Release(persist);
            Release(link);
        }
    }

    private static DockItem Rename(DockItem item, string label, string? icon)
    {
        item.Label = label;
        item.IconPath ??= icon;
        return item;
    }

    private static string? Nullable(string? v) => string.IsNullOrWhiteSpace(v) ? null : v;

    private static bool SamePath(string a, string? b) =>
        b != null && string.Equals(Environment.ExpandEnvironmentVariables(a), Environment.ExpandEnvironmentVariables(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Target of an advertised (Windows Installer) shortcut such as Office's; null for ordinary links.</summary>
    private static string? ReadMsiTarget(string shortcut)
    {
        var product = stackalloc char[40];
        var feature = stackalloc char[40];
        var component = stackalloc char[40];
        if (MsiGetShortcutTargetW(shortcut, product, feature, component) != 0 || component[0] == 0) return null;

        var buf = stackalloc char[BufferChars];
        uint len = BufferChars;
        // INSTALLSTATE_LOCAL (3) and INSTALLSTATE_SOURCE (4) carry a path.
        var state = MsiGetComponentPathW(product, component, buf, &len);
        return state is 3 or 4 && len > 0 ? new string(buf) : null;
    }

    private static int QueryInterface(void* obj, Guid* iid, void** result) =>
        ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)(*(nint**)obj)[0])(obj, iid, result);

    internal static void Release(void* obj)
    {
        if (obj != null) ((delegate* unmanaged[Stdcall]<void*, uint>)(*(nint**)obj)[2])(obj);
    }

    /// <summary>Calls a <c>Get…(psz, cch)</c> slot of IShellLinkW; slot 3 (GetPath) takes the extra find-data and flags arguments.</summary>
    private static string? GetString(void* link, int slot, int pathFlags = 0)
    {
        var buf = stackalloc char[BufferChars];
        buf[0] = '\0';
        var vtbl = *(nint**)link;
        var hr = slot == 3
            ? ((delegate* unmanaged[Stdcall]<void*, char*, int, void*, uint, int>)vtbl[3])(link, buf, BufferChars, null, (uint)pathFlags)
            : ((delegate* unmanaged[Stdcall]<void*, char*, int, int>)vtbl[slot])(link, buf, BufferChars);
        return hr < 0 || buf[0] == 0 ? null : new string(buf);
    }

    private static string? GetIconLocation(void* link, out int index)
    {
        var buf = stackalloc char[BufferChars];
        buf[0] = '\0';
        int i;
        var hr = ((delegate* unmanaged[Stdcall]<void*, char*, int, int*, int>)(*(nint**)link)[16])(link, buf, BufferChars, &i);
        index = hr < 0 ? 0 : i;
        return hr < 0 || buf[0] == 0 ? null : new string(buf);
    }

    private static string? NameFromIdList(void* pidl, uint sigdn)
    {
        char* name;
        if (SHGetNameFromIDList(pidl, sigdn, &name) != 0 || name == null) return null;
        try { return new string(name); }
        finally { CoTaskMemFree(name); }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, void** result);

    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(void* p);

    [LibraryImport("shell32.dll")]
    private static partial int SHGetNameFromIDList(void* pidl, uint sigdn, char** name);

    [LibraryImport("shell32.dll")]
    private static partial void* ILCombine(void* parent, void* child);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint bindCtx, void** pidl, uint attrsIn, uint* attrsOut);

    [LibraryImport("msi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint MsiGetShortcutTargetW(string shortcut, char* product, char* feature, char* component);

    [LibraryImport("msi.dll")]
    private static partial int MsiGetComponentPathW(char* product, char* component, char* path, uint* len);
}
