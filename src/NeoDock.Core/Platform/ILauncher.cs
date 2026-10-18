namespace NeoDock.Core.Platform;

/// <summary>Launches a dock item's target: a program, a file or folder, or a link.</summary>
public interface ILauncher
{
    void Launch(DockItem item);
}
