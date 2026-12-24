namespace NeoDock.Core.Platform;

/// <summary>An installed packaged app; <paramref name="Path"/> is its <c>shell:AppsFolder\</c> name.</summary>
public sealed record InstalledApp(string Name, string Path);

/// <summary>What the system knows about packaged apps.</summary>
public interface IAppCatalog
{
    /// <summary>Installed packaged apps, sorted by name. May be called from a background thread.</summary>
    IReadOnlyList<InstalledApp> List();

    /// <summary>Whether Windows can start the app at <paramref name="path"/> as administrator.</summary>
    bool CanElevate(string path);
}
