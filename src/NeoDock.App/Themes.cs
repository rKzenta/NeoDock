using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace NeoDock.App;

/// <summary>The settings window theme: follow Windows, light, dark, or the neon bar look.</summary>
public static class Themes
{
    /// <summary>Builds on the dark Fluent resources; App.axaml overrides the colors for it.</summary>
    public static readonly ThemeVariant Neon = new("Neon", ThemeVariant.Dark);

    private static readonly Color NeonAccent = Color.Parse("#FF5FB8");

    /// <summary><c>"light"</c>, <c>"dark"</c> or <c>"neon"</c>; anything else follows the Windows app mode.</summary>
    public static void Apply(string? theme)
    {
        if (Application.Current is not { } app) return;
        var variant = theme switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            "neon" => Neon,
            _ => ThemeVariant.Default,
        };

        // FluentTheme.Palettes accepts only Light and Dark. Neon inherits Dark, so the pink accent goes into the Dark
        // palette while neon is active and is removed again for the other themes, which keep the Windows accent.
        if (app.Styles.OfType<FluentTheme>().FirstOrDefault() is { } fluent)
        {
            if (variant == Neon) fluent.Palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = NeonAccent };
            else fluent.Palettes.Remove(ThemeVariant.Dark);
        }

        app.RequestedThemeVariant = variant;
    }

    public static bool IsNeon => Application.Current?.ActualThemeVariant == Neon;

    /// <summary>Index into <see cref="Strings.ThemeNames"/> for a stored setting.</summary>
    public static int IndexOf(string? theme) => theme switch { "light" => 1, "dark" => 2, "neon" => 3, _ => 0 };

    public static string? FromIndex(int index) => index switch { 1 => "light", 2 => "dark", 3 => "neon", _ => null };
}
