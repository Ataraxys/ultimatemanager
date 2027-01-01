using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace UltimateManager.Views;

public partial class TagChip : ContentView
{
    public static readonly BindableProperty TagProperty = BindableProperty.Create(
        nameof(Tag),
        typeof(string),
        typeof(TagChip),
        string.Empty,
        propertyChanged: OnTagChanged);

    public static readonly BindableProperty ColorIndexProperty = BindableProperty.Create(
        nameof(ColorIndex),
        typeof(int),
        typeof(TagChip),
        0,
        propertyChanged: OnTagChanged);

    public string Tag
    {
        get => (string)GetValue(TagProperty);
        set => SetValue(TagProperty, value);
    }

    public int ColorIndex
    {
        get => (int)GetValue(ColorIndexProperty);
        set => SetValue(ColorIndexProperty, value);
    }

    public TagChip()
    {
        InitializeComponent();
        ApplyTagColors();
    }

    private static void OnTagChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is TagChip chip)
            chip.ApplyTagColors();
    }

    private void ApplyTagColors()
    {
        var tag = (Tag ?? string.Empty).Trim();
        TagLabel.Text = tag;
        if (tag.Length == 0)
        {
            Bubble.BackgroundColor = Colors.Transparent;
            TagLabel.TextColor = Colors.Transparent;
            return;
        }

        var paletteIndex = ColorIndex;
        if (paletteIndex is < 1 or > 10)
        {
            // Legacy preview-only tags use a deterministic fallback until the
            // persisted Workspace definition is loaded by their editor.
            var hash = 2166136261u;
            foreach (var character in tag.ToUpperInvariant())
            {
                hash ^= character;
                hash = unchecked(hash * 16777619u);
            }
            paletteIndex = (int)(hash % 10) + 1;
        }
        var prefix = $"Tag{paletteIndex:00}";
        var resources = Microsoft.Maui.Controls.Application.Current?.Resources;
        if (resources is null ||
            !resources.TryGetValue(prefix + "Background", out var background) ||
            !resources.TryGetValue(prefix + "Foreground", out var foreground))
        {
            ApplyFallbackTagColors();
            return;
        }

        if (background is not Color backgroundColor || foreground is not Color foregroundColor)
        {
            ApplyFallbackTagColors();
            return;
        }

        Bubble.BackgroundColor = backgroundColor;
        TagLabel.TextColor = foregroundColor;
    }

    private void ApplyFallbackTagColors()
    {
        Bubble.BackgroundColor = Color.FromArgb("#E5F0FF");
        TagLabel.TextColor = Color.FromArgb("#174A91");
    }
}