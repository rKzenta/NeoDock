namespace NeoDock.Core.Platform;

/// <summary>Reads a .lnk or .url file into a self-contained item that no longer refers to the shortcut file.</summary>
public interface IShortcutResolver
{
    /// <summary>Returns null when the path is not a readable .lnk/.url shortcut.</summary>
    DockItem? Resolve(string shortcutPath);

    /// <summary>
    /// Items for the shell objects in a dragged <c>Shell IDList Array</c>, which is how things without a file path
    /// (packaged apps, Control Panel entries) arrive. Unreadable data gives an empty list.
    /// </summary>
    IReadOnlyList<DockItem> ResolveShellItems(byte[] idListArray);
}

public static class Shortcuts
{
    public static bool IsShortcut(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var p = path.Trim('"');
        return p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsExecutable(string path) =>
        System.IO.Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".com" or ".bat" or ".cmd" or ".msc" or ".ps1";

    /// <summary>File types for which Windows registers the <c>runasuser</c> verb (not .com, .ps1 or shortcuts).</summary>
    public static bool CanRunAsDifferentUser(string? path) =>
        path != null
        && System.IO.Path.GetExtension(Environment.ExpandEnvironmentVariables(path.Trim(' ', '"'))).ToLowerInvariant()
            is ".exe" or ".bat" or ".cmd" or ".msc";
}
