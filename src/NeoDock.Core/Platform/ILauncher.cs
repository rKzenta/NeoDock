namespace NeoDock.Core.Platform;

/// <summary>Launches a dock item's target (.exe, .lnk, .url, or any shell-associated file).</summary>
public interface ILauncher
{
    void Launch(DockItem item);
}
