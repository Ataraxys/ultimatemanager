using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Models;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Reads all persisted backup sections inside one SQLite read operation.
/// SQLite rows and legacy table details are kept inside Infrastructure.
/// </summary>
public sealed class SqliteCompleteBackupSnapshotRepository : ICompleteBackupSnapshotRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IContactRepository _contactRepository;
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteCompleteBackupSnapshotRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IContactRepository contactRepository)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _contactRepository = contactRepository ?? throw new ArgumentNullException(nameof(contactRepository));
        _migrationRunner = new SqliteMigrationRunner(database, SqliteMigrationCatalog.Create(workspaceContext));
    }

    public async Task<CompleteBackupSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.InitializeAsync(cancellationToken);
        await _migrationRunner.EnsureAppliedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        if (workspaceId == Guid.Empty)
            throw new InvalidOperationException("Aucun espace de travail actif.");

        var contacts = await _contactRepository.GetAllAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var workspace = await connection.FindAsync<WorkspaceRow>(workspaceId)
                ?? throw new InvalidOperationException("L’espace de travail est introuvable.");

            var templates = await connection.Table<EntityTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var templateIds = templates.Select(item => item.Id).ToHashSet();

            var blockTemplates = await connection.Table<BlockTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var blockTemplateIds = blockTemplates.Select(item => item.Id).ToHashSet();
            var blockTemplateFields = (await connection.Table<BlockTemplateFieldRow>().ToListAsync())
                .Where(item => blockTemplateIds.Contains(item.BlockTemplateId)).ToList();

            var blocks = (await connection.Table<BlockDefinitionRow>().ToListAsync())
                .Where(item => templateIds.Contains(item.TemplateId)).ToList();
            var blockIds = blocks.Select(item => item.Id).ToHashSet();
            var fields = (await connection.Table<FieldDefinitionRow>().ToListAsync())
                .Where(item => blockIds.Contains(item.BlockDefinitionId)).ToList();
            var fieldIds = fields.Select(item => item.Id).ToHashSet();

            var records = await connection.Table<EntityRecordRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var recordIds = records.Select(item => item.Id).ToHashSet();
            var recordBlocks = (await connection.Table<BlockInstanceRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId)).ToList();
            var values = (await connection.Table<FieldValueRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId) && fieldIds.Contains(item.FieldDefinitionId))
                .ToList();

            return new CompleteBackupSnapshot(
                workspace.Id,
                JsonSerializer.Serialize(workspace, SerializerOptions),
                contacts,
                JsonSerializer.Serialize(templates, SerializerOptions),
                JsonSerializer.Serialize(blocks, SerializerOptions),
                JsonSerializer.Serialize(fields, SerializerOptions),
                JsonSerializer.Serialize(records, SerializerOptions),
                JsonSerializer.Serialize(recordBlocks, SerializerOptions),
                JsonSerializer.Serialize(values, SerializerOptions),
                JsonSerializer.Serialize(blockTemplates, SerializerOptions),
                JsonSerializer.Serialize(blockTemplateFields, SerializerOptions),
                fields.ToDictionary(field => field.Id, field => field.FieldType));
        }, cancellationToken);
    }
}
