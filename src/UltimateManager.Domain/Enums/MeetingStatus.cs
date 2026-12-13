namespace UltimateManager.Domain.Enums;

/// <summary>
/// Lifecycle state of a meeting. Numeric values are persisted in SQLite.
/// </summary>
public enum MeetingStatus
{
    Planned = 0,
    Completed = 1,
    Cancelled = 2
}
