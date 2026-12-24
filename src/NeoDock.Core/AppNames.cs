namespace NeoDock.Core;

/// <summary>Shell names of packaged apps: <c>shell:AppsFolder\&lt;PackageFamilyName&gt;!&lt;AppId&gt;</c>.</summary>
public static class AppNames
{
    public const string Prefix = @"shell:AppsFolder\";

    private const int PublisherIdLength = 13;

    /// <summary>A parsing name that only the shell understands, not a file path.</summary>
    public static bool IsShellName(string? path) =>
        path != null && path.Trim(' ', '"').StartsWith("shell:", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether <paramref name="id"/> has the AppUserModelID form of a packaged app: <c>Name_publisherid!AppId</c>.
    /// Desktop programs also have AppUserModelIDs, but not in this form.
    /// </summary>
    public static bool IsPackagedId(string id)
    {
        var bang = id.IndexOf('!');
        if (bang < 0 || bang != id.LastIndexOf('!') || bang == id.Length - 1) return false;
        if (id.AsSpan().IndexOfAny('\\', '/', ':') >= 0) return false;

        // The family name ends with "_" and the 13-character publisher id, after a non-empty package name.
        var underscore = bang - PublisherIdLength - 1;
        if (underscore < 1 || id[underscore] != '_') return false;
        for (var i = underscore + 1; i < bang; i++)
        {
            if (!char.IsAsciiLetterOrDigit(id[i])) return false;
        }

        return true;
    }

    /// <summary>The AppUserModelID in a packaged app's path (with or without the prefix), or null for anything else.</summary>
    public static string? PackagedId(string? path)
    {
        if (path == null) return null;
        var id = path.Trim(' ', '"');
        if (id.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) id = id[Prefix.Length..];
        return IsPackagedId(id) ? id : null;
    }

    /// <summary>
    /// What to hand the shell for an app item's path: a packaged AppUserModelID typed or pasted without the prefix
    /// does not parse, so it gets one; anything else is returned as it is.
    /// </summary>
    public static string ShellPath(string path) => PackagedId(path) is { } id ? Prefix + id : path;

    /// <summary>
    /// Fixes items saved as a file whose path is a bare packaged AppUserModelID (older versions made these from
    /// Store-app shortcuts). Returns whether anything changed.
    /// </summary>
    public static bool Repair(AppConfig config)
    {
        var changed = false;
        foreach (var item in config.Docks.SelectMany(d => d.Items))
        {
            if (item.Kind != DockItemKind.File) continue;
            var id = item.Path.Trim(' ', '"');
            if (!IsPackagedId(id)) continue;
            item.Kind = DockItemKind.App;
            item.Path = Prefix + id;
            changed = true;
        }

        return changed;
    }
}
