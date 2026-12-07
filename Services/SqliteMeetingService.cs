using SQLite;
using UltimateManager.Models;
using UltimateManager.Infrastructure.Persistence.Entities;

using UltimateManager.Infrastructure.Persistence;

namespace UltimateManager.Services;

public sealed class SqliteMeetingService : IMeetingService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteMeetingService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _initializationTask = new Lazy<Task>(InitializeAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    private async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<Meeting>());
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Meeting>> GetBetweenAsync(
        DateTime startInclusive,
        DateTime endExclusive,
        CancellationToken cancellationToken = default)
    {
        if (endExclusive <= startInclusive) throw new ArgumentOutOfRangeException(nameof(endExclusive));
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(connection => connection.Table<Meeting>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.EndAt > startInclusive && item.StartAt < endExclusive)
            .OrderBy(item => item.StartAt)
            .ToListAsync(), cancellationToken);
    }

    public async Task<IReadOnlyList<Meeting>> GetForContactAsync(
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) return [];
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(connection => connection.Table<Meeting>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ContactId == contactId)
            .OrderBy(item => item.StartAt)
            .ToListAsync(), cancellationToken);
    }

    public async Task<Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var meeting = await _database.ReadAsync(connection => connection.FindAsync<Meeting>(meetingId), cancellationToken);
        return meeting?.WorkspaceId == _workspaceContext.WorkspaceId ? meeting : null;
    }

    public async Task<IReadOnlyList<Meeting>> GetConflictsAsync(
        DateTime startInclusive,
        DateTime endExclusive,
        Guid? excludeMeetingId = null,
        CancellationToken cancellationToken = default)
    {
        if (endExclusive <= startInclusive) throw new ArgumentOutOfRangeException(nameof(endExclusive));
        await EnsureInitializedAsync(cancellationToken);
        var meetings = await _database.ReadAsync(connection => connection.Table<Meeting>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.EndAt > startInclusive && item.StartAt < endExclusive &&
                           item.Status != MeetingStatus.Cancelled)
            .OrderBy(item => item.StartAt)
            .ToListAsync(), cancellationToken);
        return meetings.Where(item => excludeMeetingId is null || item.Id != excludeMeetingId.Value).ToList();
    }

    public async Task<Meeting> SaveAsync(Meeting meeting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        if (string.IsNullOrWhiteSpace(meeting.Title))
            throw new ArgumentException("Le titre du rendez-vous est obligatoire.", nameof(meeting));
        if (meeting.EndAt <= meeting.StartAt)
            throw new ArgumentException("L’heure de fin doit être postérieure à l’heure de début.", nameof(meeting));

        await EnsureInitializedAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(connection =>
        {
            if (meeting.ContactId is Guid contactId)
            {
                var contact = connection.Find<ClientRow>(contactId);
                if (contact is null || contact.WorkspaceId != _workspaceContext.WorkspaceId)
                    throw new InvalidOperationException("Le contact associé n’existe pas dans cet espace de travail.");
            }

            var existing = meeting.Id == Guid.Empty ? null : connection.Find<Meeting>(meeting.Id);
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
            if (existing is null)
            {
                if (meeting.Id == Guid.Empty) meeting.Id = Guid.NewGuid();
                connection.Insert(meeting);
            }
            else
            {
                connection.Update(meeting);
            }
        }, cancellationToken);
        return meeting;
    }

    public async Task DeleteAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var meeting = connection.Find<Meeting>(meetingId);
            if (meeting is not null && meeting.WorkspaceId == _workspaceContext.WorkspaceId)
                connection.Delete<Meeting>(meetingId);
        }, cancellationToken);
    }

    public async Task DetachContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) return;
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var meetings = connection.Table<Meeting>()
                .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ContactId == contactId)
                .ToList();
            foreach (var meeting in meetings)
            {
                meeting.ContactId = null;
                meeting.UpdatedAt = DateTime.UtcNow;
                connection.Update(meeting);
            }
        }, cancellationToken);
    }
}
