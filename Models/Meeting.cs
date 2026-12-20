using System.Globalization;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Models;

/// <summary>
/// Presentation-facing appointment model retained for existing MAUI pages and view models.
/// Persistence is represented separately by Infrastructure's MeetingRow.
/// </summary>
public sealed class Meeting
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ContactId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsAllDay { get; set; }
    public bool ReminderEnabled { get; set; }
    public int ReminderMinutesBefore { get; set; } = 15;
    public AddressValue? MeetingAddress { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public MeetingStatus Status { get; set; } = MeetingStatus.Planned;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string ContactName { get; set; } = string.Empty;

    public bool HasMeetingLocation =>
        MeetingAddress?.Location is not null ||
        !string.IsNullOrWhiteSpace(MeetingAddress?.Address) ||
        !string.IsNullOrWhiteSpace(Location);

    public string MeetingAddressDisplay
    {
        get
        {
            var address = MeetingAddress?.Address;
            if (string.IsNullOrWhiteSpace(address)) address = Location;
            var point = MeetingAddress?.Location;
            if (point is null) return address ?? string.Empty;
            var coordinates = $"GPS : {point.Latitude.ToString("F6", CultureInfo.InvariantCulture)}, {point.Longitude.ToString("F6", CultureInfo.InvariantCulture)}";
            return string.IsNullOrWhiteSpace(address) ? coordinates : $"{address} · {coordinates}";
        }
    }

    public string DateDisplay => IsAllDay
        ? StartAt.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture)
        : StartAt.ToString("dddd d MMMM yyyy · HH:mm", CultureInfo.CurrentCulture);

    public string TimeDisplay => IsAllDay
        ? "Toute la journée"
        : $"{StartAt:HH:mm} – {EndAt:HH:mm}";

    public string ContactDisplay => string.IsNullOrWhiteSpace(ContactName) ? "Sans contact associé" : ContactName;

    public string StatusDisplay => Status switch
    {
        MeetingStatus.Completed => "Terminé",
        MeetingStatus.Cancelled => "Annulé",
        _ => "Prévu"
    };
}
