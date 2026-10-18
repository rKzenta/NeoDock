namespace NeoDock.Platform.Windows;

/// <summary>Parser of the <c>[InternetShortcut]</c> section of a .url file.</summary>
internal static class UrlShortcutFile
{
    public static (string? Url, string? IconFile, int IconIndex)? Read(string urlPath)
    {
        if (!File.Exists(urlPath)) return null;
        string? url = null, file = null;
        var index = 0;
        var inShortcut = false;
        foreach (var line in File.ReadLines(urlPath))
        {
            // Skip sections such as [InternetShortcut.A], which hold UTF-7 encoded duplicates.
            if (line.StartsWith('[')) inShortcut = line.Trim().Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
            if (!inShortcut) continue;
            if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                url = line[4..].Trim();
            else if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                file = line[9..].Trim();
            else if (line.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(line[10..].Trim(), out index);
        }

        return (url, string.IsNullOrEmpty(file) ? null : file, index);
    }
}
