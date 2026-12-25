using CommunityToolkit.Mvvm.ComponentModel;

namespace UltimateManager.ViewModels;

/// <summary>A single day cell in the agenda month grid.</summary>
public sealed partial class CalendarDayItem : ObservableObject
{
    public DateTime Date { get; init; }
    public string DayNumber { get; init; } = string.Empty;
    public string MeetingCountText { get; init; } = string.Empty;

    [ObservableProperty]
    private bool isSelected;

    public bool IsCurrentMonth { get; init; }
    public bool IsToday { get; init; }
}
