using CommunityToolkit.Mvvm.ComponentModel;

namespace UltimateManager.ViewModels;

/// <summary>A single day cell in the agenda month grid.</summary>
public sealed partial class CalendarDayItem : ObservableObject
{
    public DateTime Date { get; init; }
    public string DayNumber { get; init; } = string.Empty;
    public string DayLabel { get; init; } = string.Empty;
    public bool HasMeetings { get; init; }
    public string MeetingCountText { get; init; } = string.Empty;

    [ObservableProperty]
    private bool isSelected;

    public string AccessibilityDescription =>
        $"{Date.ToString("dddd d MMMM", System.Globalization.CultureInfo.CurrentCulture)}, " +
        (string.IsNullOrWhiteSpace(MeetingCountText) ? "aucun rendez-vous" :
            $"{MeetingCountText} rendez-vous") +
        (IsSelected ? ", jour sélectionné" : string.Empty);

    partial void OnIsSelectedChanged(bool value) =>
        OnPropertyChanged(nameof(AccessibilityDescription));

    public bool IsCurrentMonth { get; init; }
    public bool IsToday { get; init; }
}
