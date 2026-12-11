using NeoDock.Platform.Windows;

namespace NeoDock.App;

/// <summary>The active UI language. Read texts through <see cref="S"/>; windows re-read them on <see cref="Changed"/>.</summary>
public static class Loc
{
    private const int RussianPrimaryLanguage = 0x19;

    public static Strings S { get; private set; } = Strings.En;

    /// <summary>Raised on the UI thread after <see cref="Apply"/> switched to a different language.</summary>
    public static event Action? Changed;

    /// <summary><c>"en"</c> or <c>"ru"</c> picks a language; anything else follows the Windows display language.</summary>
    public static void Apply(string? language)
    {
        var next = language switch
        {
            "ru" => Strings.Ru,
            "en" => Strings.En,
            _ => NativeWindow.GetUserUiPrimaryLanguage() == RussianPrimaryLanguage ? Strings.Ru : Strings.En,
        };

        if (ReferenceEquals(next, S)) return;
        S = next;
        Changed?.Invoke();
    }

    /// <summary>Index into <see cref="Strings.LanguageNames"/> for a stored setting.</summary>
    public static int IndexOf(string? language) => language switch { "en" => 1, "ru" => 2, _ => 0 };

    public static string? FromIndex(int index) => index switch { 1 => "en", 2 => "ru", _ => null };
}
