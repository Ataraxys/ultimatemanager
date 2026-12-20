using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Meetings;

/// <summary>
/// SQLite adapter for workspace-scoped meetings. It maps persistence rows to Domain
/// entities and validates optional Contact ownership transactionally.
/// </summary>
public sealed class SqliteMeetingRepository : IMeetingRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteMeetingRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _migrationRunner = new SqliteMigrationRunner(_database, SqliteMigrationCatalog.Create(_workspaceContext));
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _migrationRunner.EnsureAppliedAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Meeting>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<Meeting>> GetBetweenAsync(DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default)
    {
        var range = MeetingTimeRange.Create(startInclusive, endExclusive);
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.EndAt > range.Start && item.StartAt < range.End)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<Meeting>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) return [];
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ContactId == contactId)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var row = await _database.ReadAsync(connection => connection.FindAsync<MeetingRow>(meetingId), cancellationToken);
        return row?.WorkspaceId == _workspaceContext.WorkspaceId ? Map(row) : null;
    }

    public async Task<IReadOnlyList<Meeting>> GetConflictsAsync(DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null, CancellationToken cancellationToken = default)
    {
        var range = MeetingTimeRange.Create(startInclusive, endExclusive);
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.EndAt > range.Start && item.StartAt < range.End &&
                           item.Status != MeetingStatus.Cancelled)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Where(item => excludeMeetingId is null || item.Id != excludeMeetingId.Value).Select(Map).ToList();
    }

    public async Task<Meeting> SaveAsync(Meeting meeting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        meeting.Validate();
        await EnsureInitializedAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(connection =>
        {
            if (meeting.ContactId is Guid contactId)
            {
                var contact = connection.Find<ContactRow>(contactId);
                if (contact is null || contact.WorkspaceId != _workspaceContext.WorkspaceId)
                    throw new InvalidOperationException("Le contact associé n’existe pas dans cet espace de travail.");
            }

            var existing = meeting.Id == Guid.Empty ? null : connection.Find<MeetingRow>(meeting.Id);
            if (existing is not null && existing.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Ce rendez-vous n’appartient pas à cet espace de travail.");

            meeting.WorkspaceId = _workspaceContext.WorkspaceId;
            meeting.Title = meeting.Title.Trim();
            meeting.Location = meeting.Location?.Trim() ?? string.Empty;
            meeting.Notes = meeting.Notes?.Trim() ?? string.Empty;
            meeting.StartAt = DateTime.SpecifyKind(meeting.StartAt, DateTimeKind.Unspecified);
            meeting.EndAt = DateTime.SpecifyKind(meeting.EndAt, DateTimeKind.Unspecified);
            meeting.CreatedAt = existing?.CreatedAt ?? (meeting.CreatedAt == default ? now : meeting.CreatedAt);
            meeting.UpdatedAt = now;
            var row = Map(meeting);
            if (existing is null)
            {
                if (meeting.Id == Guid.Empty) meeting.Id = Guid.NewGuid();
                row.Id = meeting.Id;
                connection.Insert(row);
            }
            else
            {
                connection.Update(row);
            }
        }, cancellationToken);
        return meeting;
    }

    public async Task DeleteAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var meeting = connection.Find<MeetingRow>(meetingId);
            if (meeting is not null && meeting.WorkspaceId == _workspaceContext.WorkspaceId)
                connection.Delete<MeetingRow>(meetingId);
        }, cancellationToken);
    }

    public async Task DetachContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) return;
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var meetings = connection.Table<MeetingRow>()
                .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ContactId == contactId).ToList();
            foreach (var meeting in meetings)
            {
                meeting.ContactId = null;
                meeting.UpdatedAt = DateTime.UtcNow;
                connection.Update(meeting);
            }
        }, cancellationToken);
    }

    private static AddressValue? ReadAddress(string? storedValue)
    {
        if (string.IsNullOrWhiteSpace(storedValue)) return null;
        if (!storedValue.TrimStart().StartsWith("{", StringComparison.Ordinal))
            return new AddressValue { Address = storedValue };
        try { return JsonSerializer.Deserialize<AddressValue>(storedValue, new JsonSerializerOptions(JsonSerializerDefaults.Web)); }
        catch (JsonException) { return new AddressValue { Address = storedValue }; }
    }

    private static Meeting Map(MeetingRow row) => new()
    {
        Id = row.Id, WorkspaceId = row.WorkspaceId, ContactId = row.ContactId,
        StartAt = row.StartAt, EndAt = row.EndAt, Title = row.Title, IsAllDay = row.IsAllDay, ReminderEnabled = row.ReminderEnabled,
        ReminderMinutesBefore = row.ReminderMinutesBefore,
        MeetingAddress = ReadAddress(row.Location), Location = ReadAddress(row.Location)?.Address ?? row.Location, Notes = row.Notes, Status = row.Status,
        CreatedAt = row.CreatedAt, UpdatedAt = row.UpdatedAt
    };

    private static MeetingRow Map(Meeting meeting) => new()
    {
        Id = meeting.Id, WorkspaceId = meeting.WorkspaceId, ContactId = meeting.ContactId,
        StartAt = meeting.StartAt, EndAt = meeting.EndAt, Title = meeting.Title, IsAllDay = meeting.IsAllDay, ReminderEnabled = meeting.ReminderEnabled,
        ReminderMinutesBefore = meeting.ReminderMinutesBefore,
        Location = meeting.MeetingAddress is null ? meeting.Location : JsonSerializer.Serialize(meeting.MeetingAddress, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Notes = meeting.Notes, Status = meeting.Status,
        CreatedAt = meeting.CreatedAt, UpdatedAt = meeting.UpdatedAt
    };
}
