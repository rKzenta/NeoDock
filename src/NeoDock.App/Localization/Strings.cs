namespace NeoDock.App;

/// <summary>
/// Every user-visible text of the app. Members are <c>required</c>, so adding one makes the build fail
/// until both <see cref="En"/> and <see cref="Ru"/> provide it. Enum-indexed arrays follow the enum order
/// (<c>Edge</c>: Left, Top, Right, Bottom; <c>ActivationFx</c>: None, Blink, Bounce; <c>DockItemKind</c>: Program, File, Link, App).
/// </summary>
public sealed partial class Strings
{
    // Navigation and window chrome
    public required string SettingsTitle { get; init; }
    public required string Back { get; init; }
    public required string Docks { get; init; }
    public required string AddDock { get; init; }
    public required string General { get; init; }
    public required string About { get; init; }
    public required string Items { get; init; }
    public required string NewItem { get; init; }
    public required Func<int, string> ItemsCount { get; init; }
    public required string NoDocks { get; init; }
    public required string NoDocksHint { get; init; }

    // Dock page
    public required string DockName { get; init; }
    public required string DockNameDesc { get; init; }
    public required string FindOnScreen { get; init; }
    public required string FindOnScreenDesc { get; init; }
    public required string Find { get; init; }
    public required string RemoveDock { get; init; }
    public required string RemoveDockDesc { get; init; }
    public required string RemoveDockQuestion { get; init; }
    public required string RemoveDockDetail { get; init; }
    public required string Cancel { get; init; }
    public required string Duplicate { get; init; }
    public required string RemoveDockMenu { get; init; }
    public required Func<string, string> CopyName { get; init; }
    public required Func<string, string> InstallQuestion { get; init; }
    public required string Remove { get; init; }
    public required string Placement { get; init; }
    public required string Edge { get; init; }
    public required string Monitor { get; init; }
    public required string Primary { get; init; }
    public required string Position { get; init; }
    public required string PositionDesc { get; init; }
    public required string Appearance { get; init; }
    public required string IconSize { get; init; }
    public required string IconOpacity { get; init; }
    public required string IconSpacing { get; init; }
    public required string Magnification { get; init; }
    public required string MagnificationDesc { get; init; }
    public required string LaunchEffect { get; init; }
    public required string LaunchEffectDesc { get; init; }
    public required string Behaviour { get; init; }
    public required string StayBelow { get; init; }
    public required string StayBelowDesc { get; init; }
    public required string RevealDelay { get; init; }
    public required string RevealDelayDesc { get; init; }
    public required string ReserveSpace { get; init; }
    public required string ReserveSpaceDesc { get; init; }
    public required string LockDock { get; init; }
    public required string LockDockDesc { get; init; }
    public required string UnitMs { get; init; }
    public required string[] EdgeNames { get; init; }
    public required string[] EffectNames { get; init; }
    public required string[] NewDockNames { get; init; }

    // Items page
    public required string AddItems { get; init; }
    public required string AddItemsTitle { get; init; }
    public required string ConvertShortcuts { get; init; }
    public required Func<int, string> ShortcutsFailed { get; init; }
    public required string NoItems { get; init; }
    public required string NoItemsHint { get; init; }
    public required string DropTip { get; init; }
    public required string MoveUp { get; init; }
    public required string MoveDown { get; init; }
    public required string Edit { get; init; }
    public required string RemoveItem { get; init; }

    // Item page
    public required string ItemName { get; init; }
    public required string ItemType { get; init; }
    public required string[] KindNames { get; init; }
    public required string Target { get; init; }
    public required string Program { get; init; }
    public required string ProgramDesc { get; init; }
    public required string Arguments { get; init; }
    public required string ArgumentsDesc { get; init; }
    public required string WorkingDir { get; init; }
    public required string WorkingDirDesc { get; init; }
    public required string RunAsAdmin { get; init; }
    public required string RunAsAdminDesc { get; init; }
    public required string RunAsDifferentUser { get; init; }
    public required string RunAsDifferentUserDesc { get; init; }
    public required string FileOrFolder { get; init; }
    public required string FileOrFolderDesc { get; init; }
    public required string Url { get; init; }
    public required string UrlDesc { get; init; }
    public required string Browse { get; init; }
    public required string Folder { get; init; }
    public required string ChooseProgram { get; init; }
    public required string ChooseFile { get; init; }
    public required string ChooseFolder { get; init; }
    public required string OpenFileLocation { get; init; }
    public required string FileNotFound { get; init; }
    public required string Open { get; init; }
    public required string IconSection { get; init; }
    public required string IconFile { get; init; }
    public required string IconFileDesc { get; init; }
    public required string IconsFromFile { get; init; }
    public required string IconsFromFileDesc { get; init; }
    public required string Choose { get; init; }
    public required string ResetIcon { get; init; }
    public required string IconFilesFilter { get; init; }
    public required string ShortcutNote { get; init; }
    public required string ConvertToStandalone { get; init; }
    public required string ShortcutUnreadable { get; init; }
    public required string RemoveItemDesc { get; init; }

    // Packaged apps: the item page and the installed apps page
    public required string AddApps { get; init; }
    public required string InstalledApps { get; init; }
    public required string SearchApps { get; init; }
    public required string LoadingApps { get; init; }
    public required string NoApps { get; init; }
    public required string NoAppMatches { get; init; }
    public required string Add { get; init; }
    public required string Added { get; init; }
    public required string App { get; init; }
    public required string AppDesc { get; init; }
    public required string AppArgumentsDesc { get; init; }

    // Icon picker
    public required string ChooseIconTitle { get; init; }
    public required string NoIcons { get; init; }
    public required string PickerHint { get; init; }

    // General and About
    public required string Startup { get; init; }
    public required string StartupDesc { get; init; }
    public required string Language { get; init; }
    public required string LanguageDesc { get; init; }
    public required string[] LanguageNames { get; init; }
    public required string Theme { get; init; }
    public required string ThemeDesc { get; init; }
    public required string[] ThemeNames { get; init; }
    public required Func<string, string> VersionLabel { get; init; }
    public required string AboutText { get; init; }
    public required string ProjectPage { get; init; }

    // Updates
    public required string Updates { get; init; }
    public required string CheckNow { get; init; }
    public required string Checking { get; init; }
    public required Func<string, string> UpToDate { get; init; }
    public required Func<string, string> UpdateAvailable { get; init; }
    public required string DownloadInstall { get; init; }
    public required Func<string, string> UpdateConfirm { get; init; }
    public required string Install { get; init; }
    public required Func<int, string> Downloading { get; init; }
    public required Func<string, string> UpdateFailed { get; init; }
    public required string WhatsNew { get; init; }
    public required string AutoUpdate { get; init; }
    public required string AutoUpdateDesc { get; init; }
    public required Func<string, string> TrayUpdate { get; init; }

    // Dock menus, tray and the empty-dock placeholder
    public required string MenuOpen { get; init; }
    public required string MenuEditItem { get; init; }
    public required string MenuRemoveItem { get; init; }
    public required string MenuDockSettings { get; init; }
    public required string MenuAppSettings { get; init; }
    public required string MenuExit { get; init; }
    public required string TraySettings { get; init; }
    public required Func<string, string> TrayDockSettings { get; init; }
    public required string EmptyDockTip { get; init; }

    /// <summary>Picks the singular / paucal / plural form the way Russian counts (1, 2-4, 5-20, 21, 22-24, ...).</summary>
    internal static string RuPlural(int n, string one, string few, string many)
    {
        var m100 = Math.Abs(n) % 100;
        var m10 = m100 % 10;
        return m100 is >= 11 and <= 14 ? many : m10 == 1 ? one : m10 is >= 2 and <= 4 ? few : many;
    }
}
