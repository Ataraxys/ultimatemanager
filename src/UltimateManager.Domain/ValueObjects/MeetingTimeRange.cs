namespace UltimateManager.Domain.ValueObjects;

/// <summary>
/// Represents a valid, half-open meeting interval [Start, End).
/// Adjacent meetings are therefore allowed without being considered overlapping.
/// </summary>
public readonly record struct MeetingTimeRange
{
    private MeetingTimeRange(DateTime start, DateTime end)
    {
        Start = start;
        End = end;
    }

    public DateTime Start { get; }
    public DateTime End { get; }

    public static MeetingTimeRange Create(DateTime start, DateTime end)
    {
        if (end <= start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), "La fin doit être strictement postérieure au début.");
        }

        return new MeetingTimeRange(start, end);
    }

    public bool Overlaps(MeetingTimeRange other) =>
        Start < other.End && other.Start < End;
}
