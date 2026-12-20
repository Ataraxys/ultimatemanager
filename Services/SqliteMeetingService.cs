using UltimateManager.Application.Abstractions;
using DomainMeeting = UltimateManager.Domain.Entities.Meeting;
using PresentationMeeting = UltimateManager.Models.Meeting;

namespace UltimateManager.Services;

/// <summary>
/// MAUI compatibility adapter. It maps Domain meetings to the presentation model;
/// repository selection and SQLite composition are owned by the application host.
/// </summary>
public sealed class SqliteMeetingService : IMeetingService
{
    private readonly IMeetingRepository _repository;

    public SqliteMeetingService(IMeetingRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IReadOnlyList<PresentationMeeting>> GetBetweenAsync(
        DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default) =>
        (await _repository.GetBetweenAsync(startInclusive, endExclusive, cancellationToken)).Select(Map).ToList();

    public async Task<IReadOnlyList<PresentationMeeting>> GetForContactAsync(
        Guid contactId, CancellationToken cancellationToken = default) =>
        (await _repository.GetForContactAsync(contactId, cancellationToken)).Select(Map).ToList();

    public async Task<PresentationMeeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default) =>
        (await _repository.GetByIdAsync(meetingId, cancellationToken)) is { } meeting ? Map(meeting) : null;

    public async Task<IReadOnlyList<PresentationMeeting>> GetConflictsAsync(
        DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null,
        CancellationToken cancellationToken = default) =>
        (await _repository.GetConflictsAsync(startInclusive, endExclusive, excludeMeetingId, cancellationToken))
            .Select(Map).ToList();

    public async Task<PresentationMeeting> SaveAsync(PresentationMeeting meeting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        var saved = await _repository.SaveAsync(Map(meeting), cancellationToken);
        CopyPersistenceValues(saved, meeting);
        return meeting;
    }

    public Task DeleteAsync(Guid meetingId, CancellationToken cancellationToken = default) =>
        _repository.DeleteAsync(meetingId, cancellationToken);

    public Task DetachContactAsync(Guid contactId, CancellationToken cancellationToken = default) =>
        _repository.DetachContactAsync(contactId, cancellationToken);

    private static DomainMeeting Map(PresentationMeeting meeting) => new()
    {
        Id = meeting.Id, WorkspaceId = meeting.WorkspaceId, ContactId = meeting.ContactId,
        StartAt = meeting.StartAt, EndAt = meeting.EndAt, Title = meeting.Title,
        IsAllDay = meeting.IsAllDay, ReminderEnabled = meeting.ReminderEnabled,
        ReminderMinutesBefore = meeting.ReminderMinutesBefore, MeetingAddress = meeting.MeetingAddress, Location = meeting.Location, Notes = meeting.Notes,
        Status = meeting.Status, CreatedAt = meeting.CreatedAt, UpdatedAt = meeting.UpdatedAt
    };

    private static PresentationMeeting Map(DomainMeeting meeting) => new()
    {
        Id = meeting.Id, WorkspaceId = meeting.WorkspaceId, ContactId = meeting.ContactId,
        StartAt = meeting.StartAt, EndAt = meeting.EndAt, Title = meeting.Title,
        IsAllDay = meeting.IsAllDay, ReminderEnabled = meeting.ReminderEnabled,
        ReminderMinutesBefore = meeting.ReminderMinutesBefore, MeetingAddress = meeting.MeetingAddress, Location = meeting.Location, Notes = meeting.Notes,
        Status = meeting.Status, CreatedAt = meeting.CreatedAt, UpdatedAt = meeting.UpdatedAt
    };

    private static void CopyPersistenceValues(DomainMeeting source, PresentationMeeting target)
    {
        target.Id = source.Id;
        target.WorkspaceId = source.WorkspaceId;
        target.ContactId = source.ContactId;
        target.StartAt = source.StartAt;
        target.EndAt = source.EndAt;
        target.Title = source.Title;
        target.ReminderEnabled = source.ReminderEnabled;
        target.ReminderMinutesBefore = source.ReminderMinutesBefore;
        target.MeetingAddress = source.MeetingAddress;
        target.Location = source.Location;
        target.Notes = source.Notes;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
    }
}
