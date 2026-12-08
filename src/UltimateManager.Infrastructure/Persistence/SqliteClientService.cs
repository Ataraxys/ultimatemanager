using SQLite;
using UltimateManager.Application.Backups;
using UltimateManager.Application.Clients;
using UltimateManager.Application.Workspaces;
using UltimateManager.Domain.Clients;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence.Mappers;

namespace UltimateManager.Infrastructure.Persistence;

public sealed class SqliteClientService : IClientService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;
    private readonly IClientBackupSnapshotService _backupService;

    public SqliteClientService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IClientBackupSnapshotService backupService)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _backupService = backupService;
        _initializationTask = new Lazy<Task>(InitializeTablesAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<ClientRow>()
            .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(client => client.Identity)
            .ThenBy(client => client.LastName)
            .ThenBy(client => client.FirstName)
            .ToListAsync(), cancellationToken);
        return rows.Select(ClientMapper.ToDomain).ToList();
    }

    public async Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var client = await connection.FindAsync<ClientRow>(id);
            return client?.WorkspaceId == _workspaceContext.WorkspaceId ? ClientMapper.ToDomain(client) : null;
        }, cancellationToken);
    }

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(ClientMapper.ToRow(client)), cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
        return client;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Find<ClientRow>(client.Id);
            if (existing is null || existing.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le client n’existe pas dans l’espace de travail actif.");
            }

            client.WorkspaceId = existing.WorkspaceId;
            client.CreatedAt = existing.CreatedAt;
            connection.Update(ClientMapper.ToRow(client));
        }, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
        return client;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var client = connection.Find<ClientRow>(id);
            if (client is null || client.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                return;
            }

            var meetingsTableExists = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Meetings'") > 0;
            if (meetingsTableExists)
            {
                connection.Execute("UPDATE Meetings SET ContactId = NULL WHERE WorkspaceId = ? AND ContactId = ?",
                    _workspaceContext.WorkspaceId, client.Id);
            }

            var records = connection.Query<ClientRecordReference>(
                "SELECT Id, TemplateId FROM EntityRecords WHERE WorkspaceId = ? AND ExternalEntityId = ?",
                _workspaceContext.WorkspaceId,
                client.Id);
            var templateIds = records.Select(record => record.TemplateId).ToHashSet();
            foreach (var record in records)
            {
                connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ?", record.Id);
                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                connection.Execute("DELETE FROM EntityRecords WHERE Id = ?", record.Id);
            }

            var privateTemplateName = $"Fiche de {client.Id:N}";
            var privateTemplates = connection.Query<ClientTemplateReference>(
                "SELECT Id, OwnerClientId FROM EntityTemplates WHERE WorkspaceId = ? AND (OwnerClientId = ? OR (OwnerClientId IS NULL AND Name = ?))",
                _workspaceContext.WorkspaceId,
                client.Id,
                privateTemplateName);
            foreach (var template in privateTemplates.Where(template =>
                         template.OwnerClientId == client.Id || templateIds.Contains(template.Id)))
            {
                var linkedRecords = connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM EntityRecords WHERE TemplateId = ?", template.Id);
                if (linkedRecords > 0)
                {
                    continue;
                }

                DeleteTemplateDefinitions(connection, template.Id);
                connection.Execute("DELETE FROM EntityTemplates WHERE Id = ?", template.Id);
            }

            connection.Delete(client);
        }, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var pattern = $"%{searchText.Trim()}%";

        var rows = await _database.ReadAsync(connection => connection.QueryAsync<ClientRow>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? AND (Identity LIKE ? OR FirstName LIKE ? OR LastName LIKE ? OR TagsJson LIKE ? OR City LIKE ? OR PhoneNumber LIKE ?) ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern), cancellationToken);
        return rows.Select(ClientMapper.ToDomain).ToList();
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private async Task InitializeTablesAsync()
    {
        await _database.InitializeAsync();
        var clientsTableExists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1);
        if (clientsTableExists)
        {
            var columns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
            if (columns.All(column => column.Name != nameof(ClientRow.WorkspaceId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(ClientRow.Identity)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN Identity TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(ClientRow.TagsJson)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN TagsJson TEXT NOT NULL DEFAULT '[]'"));
            }

            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "UPDATE Clients SET Identity = TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) WHERE Identity IS NULL OR Identity = ''"));
        }

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<ClientRow>());
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty));
    }

    private async Task RegenerateBackupAsync(CancellationToken cancellationToken)
    {
        var rows = await _database.ReadAsync(
            connection => connection.Table<ClientRow>()
                .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
                .ToListAsync(),
            cancellationToken);
        await _backupService.RegenerateAsync(rows.Select(ClientMapper.ToDomain), cancellationToken);
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Query<IdReference>(
            "SELECT Id FROM BlockDefinitions WHERE TemplateId = ?", templateId);
        foreach (var block in blocks)
        {
            var fields = connection.Query<IdReference>(
                "SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            foreach (var field in fields)
            {
                connection.Execute("DELETE FROM FieldValues WHERE FieldDefinitionId = ?", field.Id);
            }

            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM BlockDefinitions WHERE Id = ?", block.Id);
        }
    }

    private sealed class IdReference
    {
        public Guid Id { get; set; }
    }

    private sealed class ClientRecordReference
    {
        public Guid Id { get; set; }
        public Guid TemplateId { get; set; }
    }

    private sealed class ClientTemplateReference
    {
        public Guid Id { get; set; }
        public Guid? OwnerClientId { get; set; }
    }
}
