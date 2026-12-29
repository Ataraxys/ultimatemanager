using Microsoft.Maui.Graphics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace UltimateManager.Services;

public sealed class ThemeService
{
    private const string PreferenceKey = "appearance.selected-theme";
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Palettes =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["nature"] = CreateNaturePalette(),
            ["neon"] = CreatePalette("#171C27","#252E40","#303B50","#F2F5FA","#AAB6C8","#748197","#3C4960","#B6F05A","#34452F","#171C27","#50D8C8","#FF7B83"),
            // Atlantic becomes a saturated midnight-blue universe with electric-blue and cyan accents.
            ["atlantic"] = CreatePalette("#071A33","#0E2A50","#153B6B","#F4F8FF","#BDD2F0","#829DC3","#28517F","#21A7FF","#174B7C","#04182D","#FFB547","#FF667A")
        };

    public string CurrentTheme { get; private set; } = "nature";
    public event EventHandler? ThemeChanged;

    public void ApplySavedTheme() => Apply(Preferences.Default.Get(PreferenceKey, "nature"), false, false);
    public void Apply(string theme) => Apply(theme, true, true);

    private void Apply(string theme, bool persist, bool notify)
    {
        if (!Palettes.ContainsKey(theme)) theme = "nature";
        if (global::Microsoft.Maui.Controls.Application.Current is not { } app) return;
        app.UserAppTheme = AppTheme.Light;
        foreach (var (key, value) in Palettes[theme]) app.Resources[key] = Color.FromArgb(value);
        app.Resources["TagIconSource"] = ImageSource.FromFile(theme switch
        {
            "neon" => "tag-neon.svg",
            "atlantic" => "tag-atlantic.svg",
            _ => "tag-nature.svg"
        });
        app.Resources["SearchIconSource"] = ImageSource.FromFile(theme switch
        {
            "neon" => "search-neon.svg",
            "atlantic" => "search-atlantic.svg",
            _ => "search-nature.svg"
        });
        CurrentTheme = theme;
        if (persist) Preferences.Default.Set(PreferenceKey, theme);
        if (notify) ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private static IReadOnlyDictionary<string, string> CreateNaturePalette()
    {
        var values = CreatePalette("#F2F5F3","#FFFFFF","#E4F1EC","#18231F","#65746C","#94A39B","#E1E8E4","#176B57","#E4F1EC","#FFFFFF","#C47B55","#B84C4C")
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        values["PrimaryDark"] = "#A7D8C8";
        values["PrimaryDarkText"] = "#102F28";
        values["SecondaryDarkText"] = "#B8DED1";
        values["OffBlack"] = "#111A17";
        values["Gray300"] = "#C4D0CA";
        values["Gray600"] = "#46544D";
        values["Gray900"] = "#1D2A24";
        values["Gray950"] = "#111A17";
        values["MidnightBlue"] = "#183B33";
        return values;
    }

    private static IReadOnlyDictionary<string, string> CreatePalette(string pageBackground, string surface, string surfaceAlt,
        string textPrimary, string textSecondary, string textDisabled, string border, string accent, string accentSoft,
        string onAccent, string tertiary, string danger)
    {
        return new Dictionary<string, string>
        {
            ["PageBackground"] = pageBackground, ["Surface"] = surface, ["SurfaceAlt"] = surfaceAlt,
            ["TextPrimary"] = textPrimary, ["TextSecondary"] = textSecondary, ["TextDisabled"] = textDisabled,
            ["Border"] = border, ["Accent"] = accent, ["AccentSoft"] = accentSoft, ["OnAccent"] = onAccent, ["Danger"] = danger,
            ["DragTargetBackground"] = accentSoft, ["DragTargetBorder"] = accent,
            ["DragSourceBackground"] = accentSoft, ["DragInactiveBackground"] = surfaceAlt,
            ["DragInactiveBorder"] = border,
            ["Primary"] = accent, ["PrimaryDark"] = accentSoft, ["PrimaryDarkText"] = onAccent, ["Secondary"] = accentSoft,
            ["SecondaryDarkText"] = textSecondary, ["Tertiary"] = tertiary, ["White"] = "#FFFFFF", ["Black"] = textPrimary,
            ["Magenta"] = accent, ["MidnightBlue"] = textPrimary, ["OffBlack"] = pageBackground,
            ["Gray100"] = pageBackground, ["Gray200"] = border, ["Gray300"] = textDisabled, ["Gray400"] = textDisabled,
            ["Gray500"] = textSecondary, ["Gray600"] = border, ["Gray900"] = textPrimary, ["Gray950"] = pageBackground
        };
    }
}
