using UltimateManager.Infrastructure.Persistence.Meetings;
using DomainMeeting = UltimateManager.Domain.Entities.Meeting;
using PresentationMeeting = UltimateManager.PresentationMeeting;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI adapter. Keeps the presentation-facing Meeting contract stable
/// while delegating all persistence and workspace enforcement to Infrastructure.
/// </summary>
public sealed class SqliteMeetingService : IMeetingService
{
    private readonly IMeetingRepository _repository;

    public SqliteMeetingService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _repository = new SqliteMeetingRepository(database, workspaceContext);
    }

    public async Task<IReadOnlyList<Models.Meeting>> GetBetweenAsync(
        DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default) =>
        (await _repository.GetBetweenAsync(startInclusive, endExclusive, cancellationToken)).Select(Map).ToList();

    public async Task<IReadOnlyList<Models.Meeting>> GetForContactAsync(
        Guid contactId, CancellationToken cancellationToken = default) =>
        (await _repository.GetForContactAsync(contactId, cancellationToken)).Select(Map).ToList();

    public async Task<Models.Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default) =>
        (await _repository.GetByIdAsync(meetingId, cancellationToken)) is { } meeting ? Map(meeting) : null;

    public async Task<IReadOnlyList<Models.Meeting>> GetConflictsAsync(
        DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null,
        CancellationToken cancellationToken = default) =>
        (await _repository.GetConflictsAsync(startInclusive, endExclusive, excludeMeetingId, cancellationToken))
            .Select(Map).ToList();

    public async Task<Models.Meeting> SaveAsync(Models.Meeting meeting, CancellationToken cancellationToken = default)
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

    private static Meeting Map(Models.Meeting meeting) => new()
    {
        Id = meeting.Id, WorkspaceId = meeting.WorkspaceId, ContactId = meeting.ContactId,
        StartAt = meeting.StartAt, EndAt = meeting.EndAt, Title = meeting.Title,
        IsAllDay = meeting.IsAllDay, Location = meeting.Location, Notes = meeting.Notes,
        Status = meeting.Status, CreatedAt = meeting.CreatedAt, UpdatedAt = meeting.UpdatedAt
    };

    private static Models.Meeting Map(Meeting meeting) => new()
    {
        Id = meeting.Id, WorkspaceId = meeting.WorkspaceId, ContactId = meeting.ContactId,
        StartAt = meeting.StartAt, EndAt = meeting.EndAt, Title = meeting.Title,
        IsAllDay = meeting.IsAllDay, Location = meeting.Location, Notes = meeting.Notes,
        Status = meeting.Status, CreatedAt = meeting.CreatedAt, UpdatedAt = meeting.UpdatedAt
    };

    private static void CopyPersistenceValues(Meeting source, Models.Meeting target)
    {
        target.Id = source.Id;
        target.WorkspaceId = source.WorkspaceId;
        target.ContactId = source.ContactId;
        target.StartAt = source.StartAt;
        target.EndAt = source.EndAt;
        target.Title = source.Title;
        target.Location = source.Location;
        target.Notes = source.Notes;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
    }
}
