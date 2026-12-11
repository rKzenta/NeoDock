namespace NeoDock.Core.Platform;

/// <summary>Launches a dock item's target: a program, a file or folder, or a link.</summary>
public interface ILauncher
{
    void Launch(DockItem item);

    /// <summary>Opens the file manager on the folder holding <paramref name="path"/> with the entry selected.</summary>
    bool Reveal(string path);

    /// <summary>Opens a web address in the default browser.</summary>
    void OpenUrl(string url);
}
