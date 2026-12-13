using SQLite;
using UltimateManager.Application.Meetings;
using UltimateManager.Application.Workspaces;
using UltimateManager.Domain.Meetings;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence.Mappers;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>SQLite adapter for the meeting application port.</summary>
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

        // Capture the original schema before sqlite-net's CreateTableAsync. Depending
        // on the sqlite-net version, it can append mapped columns to an existing table
        // with SQLite's type default (0), which is not necessarily the domain default.
        var columnsBeforeInitialization = await _database.ReadAsync(
            connection => connection.GetTableInfoAsync("Meetings"));
        var tableExisted = columnsBeforeInitialization.Count > 0;
        var reminderEnabledWasMissing = tableExisted &&
            columnsBeforeInitialization.All(column => column.Name != nameof(MeetingRow.ReminderEnabled));
        var reminderMinutesWasMissing = tableExisted &&
            columnsBeforeInitialization.All(column => column.Name != nameof(MeetingRow.ReminderMinutesBefore));

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<MeetingRow>());

        // Preserve the established defaults for rows that predate each preference.
        // This is safe because a missing column had no user-supplied values to retain.
        await _database.ExecuteTransactionAsync(connection =>
        {
            var reminderEnabledExists = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM pragma_table_info('Meetings') WHERE name = ?",
                nameof(MeetingRow.ReminderEnabled)) > 0;
            if (!reminderEnabledExists)
            {
                connection.Execute(
                    "ALTER TABLE Meetings ADD COLUMN ReminderEnabled INTEGER NOT NULL DEFAULT 1");
            }
            if (reminderEnabledWasMissing)
            {
                connection.Execute("UPDATE Meetings SET ReminderEnabled = 1");
            }

            var reminderMinutesExists = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM pragma_table_info('Meetings') WHERE name = ?",
                nameof(MeetingRow.ReminderMinutesBefore)) > 0;
            if (!reminderMinutesExists)
            {
                connection.Execute(
                    "ALTER TABLE Meetings ADD COLUMN ReminderMinutesBefore INTEGER NOT NULL DEFAULT 15");
            }
            if (reminderMinutesWasMissing)
            {
                connection.Execute("UPDATE Meetings SET ReminderMinutesBefore = 15");
            }
        });
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Meeting>> GetBetweenAsync(DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default)
    {
        if (endExclusive <= startInclusive) throw new ArgumentOutOfRangeException(nameof(endExclusive));
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.EndAt > startInclusive && item.StartAt < endExclusive)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Select(MeetingMapper.ToDomain).ToList();
    }

    public async Task<IReadOnlyList<Meeting>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty) return [];
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ContactId == contactId)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Select(MeetingMapper.ToDomain).ToList();
    }

    public async Task<Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var row = await _database.ReadAsync(connection => connection.FindAsync<MeetingRow>(meetingId), cancellationToken);
        return row?.WorkspaceId == _workspaceContext.WorkspaceId ? MeetingMapper.ToDomain(row) : null;
    }

    public async Task<IReadOnlyList<Meeting>> GetConflictsAsync(DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null, CancellationToken cancellationToken = default)
    {
        if (endExclusive <= startInclusive) throw new ArgumentOutOfRangeException(nameof(endExclusive));
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<MeetingRow>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.EndAt > startInclusive && item.StartAt < endExclusive &&
                           item.Status != MeetingStatus.Cancelled)
            .OrderBy(item => item.StartAt).ToListAsync(), cancellationToken);
        return rows.Where(item => excludeMeetingId is null || item.Id != excludeMeetingId.Value)
            .Select(MeetingMapper.ToDomain).ToList();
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
            var row = MeetingMapper.ToRow(meeting);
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
