namespace UltimateManager.ViewModels;

/// <summary>A single day cell in the agenda month grid.</summary>
public sealed class CalendarDayItem
{
    public DateTime Date { get; init; }
    public string DayNumber { get; init; } = string.Empty;
    public string MeetingCountText { get; init; } = string.Empty;
    public bool IsSelected { get; init; }
    public bool IsCurrentMonth { get; init; }
    public bool IsToday { get; init; }
}
