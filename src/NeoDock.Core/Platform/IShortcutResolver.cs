namespace NeoDock.Core.Platform;

/// <summary>Reads a .lnk or .url file into a self-contained item that no longer refers to the shortcut file.</summary>
public interface IShortcutResolver
{
    /// <summary>Returns null when the path is not a readable .lnk/.url shortcut.</summary>
    DockItem? Resolve(string shortcutPath);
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
}
