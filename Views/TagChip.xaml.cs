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

    public string Tag
    {
        get => (string)GetValue(TagProperty);
        set => SetValue(TagProperty, value);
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

        var hash = 2166136261u;
        foreach (var character in tag.ToUpperInvariant())
        {
            hash ^= character;
            hash = unchecked(hash * 16777619u);
        }

        var hue = (hash % 360) / 360d;
        var lightBackground = Color.FromHsla(hue, 0.55, 0.91);
        var darkBackground = Color.FromHsla(hue, 0.48, 0.25);
        var lightForeground = Color.FromHsla(hue, 0.55, 0.30);
        var darkForeground = Color.FromHsla(hue, 0.48, 0.84);

        Bubble.SetAppThemeColor(BackgroundColorProperty, lightBackground, darkBackground);
        TagLabel.SetAppThemeColor(Label.TextColorProperty, lightForeground, darkForeground);
    }
}