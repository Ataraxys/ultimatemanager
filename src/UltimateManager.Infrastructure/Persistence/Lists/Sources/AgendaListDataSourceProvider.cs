using System.Globalization;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Infrastructure.Persistence.Lists.Sources;

/// <summary>
/// Adapts the existing Agenda repository to the generic list source contract.
/// It does not duplicate appointments or own appointment persistence.
/// </summary>
public sealed class AgendaListDataSourceProvider : IListDataSourceProvider
{
    private static readonly JsonSerializerOptions CriteriaOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IMeetingRepository _meetingRepository;
    private readonly IContactRepository _contactRepository;

    public AgendaListDataSourceProvider(
        IMeetingRepository meetingRepository,
        IContactRepository contactRepository)
    {
        _meetingRepository = meetingRepository ?? throw new ArgumentNullException(nameof(meetingRepository));
        _contactRepository = contactRepository ?? throw new ArgumentNullException(nameof(contactRepository));
    }

    public string Key => "agenda";

    public async Task<IReadOnlyList<ListDataSourceOccurrence>> GetOccurrencesAsync(
        ListDataSourceQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var criteria = query.IgnoreCriteria
            ? new AgendaListCriteria(IncludeCancelled: true)
            : DeserializeCriteria(query.CriteriaJson);

        if (criteria.OnlyPast && criteria.OnlyFuture)
            throw new InvalidOperationException("Les critères Agenda ne peuvent pas demander uniquement les rendez-vous passés et futurs simultanément.");

        var contactId = criteria.ContactId ?? (
            string.Equals(query.ContextEntityType, "Client", StringComparison.OrdinalIgnoreCase)
                ? query.ContextEntityId
                : null);

        var meetings = contactId is Guid id
            ? await _meetingRepository.GetForContactAsync(id, cancellationToken)
            : await _meetingRepository.GetAllAsync(cancellationToken);

        var contacts = await _contactRepository.GetAllAsync(cancellationToken);
        var contactsById = contacts.ToDictionary(contact => contact.Id);
        var now = DateTime.Now;
        return meetings
            .Where(meeting => criteria.IncludeCancelled || meeting.Status != MeetingStatus.Cancelled)
            .Where(meeting => !criteria.StartAtOrAfter.HasValue || meeting.StartAt >= criteria.StartAtOrAfter.Value)
            .Where(meeting => !criteria.StartAtBefore.HasValue || meeting.StartAt < criteria.StartAtBefore.Value)
            .Where(meeting => !criteria.OnlyPast || meeting.StartAt < now)
            .Where(meeting => !criteria.OnlyFuture || meeting.StartAt >= now)
            .OrderByDescending(meeting => meeting.StartAt)
            .Select(meeting => new ListDataSourceOccurrence(
                meeting.Id.ToString("D"),
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["agenda.contactId"] = meeting.ContactId?.ToString("D"),
                    ["agenda.client"] = meeting.ContactId is Guid meetingContactId &&
                                        contactsById.TryGetValue(meetingContactId, out var contact)
                        ? string.Join(" ", new[] { contact.FirstName, contact.LastName }.Where(part => !string.IsNullOrWhiteSpace(part))).Trim()
                        : null,
                    ["agenda.date"] = meeting.StartAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["agenda.startAt"] = meeting.StartAt.ToString("O", CultureInfo.InvariantCulture),
                    ["agenda.startTime"] = meeting.StartAt.ToString("HH:mm", CultureInfo.InvariantCulture),
                    ["agenda.endAt"] = meeting.EndAt.ToString("O", CultureInfo.InvariantCulture),
                    ["agenda.endTime"] = meeting.EndAt.ToString("HH:mm", CultureInfo.InvariantCulture),
                    ["agenda.title"] = meeting.Title,
                    ["agenda.status"] = meeting.Status.ToString(),
                    ["agenda.location"] = meeting.Location,
                    ["agenda.meetingAddress"] = meeting.MeetingAddress is null
                        ? null
                        : JsonSerializer.Serialize(meeting.MeetingAddress),
                    ["agenda.notes"] = meeting.Notes
                }))
            .ToArray();
    }

    private static AgendaListCriteria DeserializeCriteria(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new AgendaListCriteria();

        try
        {
            return JsonSerializer.Deserialize<AgendaListCriteria>(json, CriteriaOptions) ?? new AgendaListCriteria();
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Les critères de la source Agenda sont invalides.", exception);
        }
    }
}

/// <summary>
/// No date boundary means both past and future appointments are included.
/// Cancelled appointments are excluded by default.
/// </summary>
public sealed record AgendaListCriteria(
    bool IncludeCancelled = false,
    bool OnlyPast = false,
    bool OnlyFuture = false,
    DateTime? StartAtOrAfter = null,
    DateTime? StartAtBefore = null,
    Guid? ContactId = null);
