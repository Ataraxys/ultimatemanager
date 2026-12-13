using UltimateManager.Application.Backups;
using UltimateManager.Application.Workspaces;
using UltimateManager.Domain.Clients;
using UltimateManager.Domain.Meetings;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;
using UltimateManager.Infrastructure.Persistence.Mappers;
using UltimateManager.Infrastructure.Persistence.DynamicForms;

namespace UltimateManager.Infrastructure.Backups;

/// <summary>
/// Reads the legacy on-device SQLite tables and maps them to the stable Application
/// backup contract. Existing table/column names are deliberately left untouched.
/// </summary>
public sealed class SqliteCompleteBackupSnapshotReader : ICompleteBackupSnapshotReader
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteDynamicFormSchemaInitializer _dynamicFormSchema;

    public SqliteCompleteBackupSnapshotReader(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        SqliteDynamicFormSchemaInitializer dynamicFormSchema)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _dynamicFormSchema = dynamicFormSchema;
    }

    public async Task<CompleteBackupSnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _dynamicFormSchema.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<Workspace>();
            await connection.CreateTableAsync<ClientRow>();
            await connection.CreateTableAsync<MeetingRow>();
        }, cancellationToken);

        var workspaceId = _workspaceContext.WorkspaceId;
        return await _database.ReadAsync(async connection =>
        {
            var workspace = await connection.FindAsync<Workspace>(workspaceId)
                ?? throw new InvalidOperationException("L’espace de travail est introuvable.");

            var clientRows = await connection.Table<ClientRow>()
                .Where(row => row.WorkspaceId == workspaceId).ToListAsync();
            var meetingRows = await connection.Table<MeetingRow>()
                .Where(row => row.WorkspaceId == workspaceId).ToListAsync();

            var templateRows = await connection.Table<DynamicTemplateRow>()
                .Where(row => row.WorkspaceId == workspaceId).ToListAsync();
            var templateIds = templateRows.Select(row => row.Id).ToHashSet();

            var blockTemplateRows = await connection.Table<DynamicBlockTemplateRow>()
                .Where(row => row.WorkspaceId == workspaceId).ToListAsync();
            var blockTemplateIds = blockTemplateRows.Select(row => row.Id).ToHashSet();
            var blockTemplateFieldRows = (await connection.Table<DynamicBlockTemplateFieldRow>().ToListAsync())
                .Where(row => blockTemplateIds.Contains(row.BlockTemplateId)).ToList();

            var blockRows = (await connection.Table<DynamicBlockRow>().ToListAsync())
                .Where(row => templateIds.Contains(row.TemplateId)).ToList();
            var blockIds = blockRows.Select(row => row.Id).ToHashSet();
            var fieldRows = (await connection.Table<DynamicFieldRow>().ToListAsync())
                .Where(row => blockIds.Contains(row.BlockDefinitionId)).ToList();
            var fieldIds = fieldRows.Select(row => row.Id).ToHashSet();

            var recordRows = await connection.Table<DynamicRecordRow>()
                .Where(row => row.WorkspaceId == workspaceId).ToListAsync();
            var recordIds = recordRows.Select(row => row.Id).ToHashSet();
            var recordBlockRows = (await connection.Table<DynamicBlockInstanceRow>().ToListAsync())
                .Where(row => recordIds.Contains(row.EntityRecordId)).ToList();
            var valueRows = (await connection.Table<DynamicFieldValueRow>().ToListAsync())
                .Where(row => recordIds.Contains(row.EntityRecordId) && fieldIds.Contains(row.FieldDefinitionId))
                .ToList();

            return new CompleteBackupSnapshot(
                new BackupWorkspaceSnapshot
                {
                    Id = workspace.Id,
                    Name = workspace.Name,
                    DefaultTemplateId = workspace.DefaultTemplateId,
                    CreatedAt = workspace.CreatedAt
                },
                clientRows.Select(ClientMapper.ToDomain).ToArray(),
                meetingRows.Select(MeetingMapper.ToDomain).ToArray(),
                templateRows.Select(MapTemplate).ToArray(),
                blockRows.Select(MapBlock).ToArray(),
                fieldRows.Select(MapField).ToArray(),
                recordRows.Select(MapRecord).ToArray(),
                recordBlockRows.Select(MapBlockInstance).ToArray(),
                valueRows.Select(MapFieldValue).ToArray(),
                blockTemplateRows.Select(MapBlockTemplate).ToArray(),
                blockTemplateFieldRows.Select(MapBlockTemplateField).ToArray());
        }, cancellationToken);
    }

    private static BackupEntityTemplate MapTemplate(DynamicTemplateRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        OwnerClientId = row.OwnerClientId,
        IsReusable = row.IsReusable,
        IsSystem = row.IsSystem,
        Name = row.Name,
        EntityType = row.EntityType,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    private static BackupBlockDefinition MapBlock(DynamicBlockRow row) => new()
    {
        Id = row.Id,
        TemplateId = row.TemplateId,
        Name = row.Name,
        DisplayOrder = row.DisplayOrder
    };

    private static BackupFieldDefinition MapField(DynamicFieldRow row) => new()
    {
        Id = row.Id,
        LogicalId = row.LogicalId,
        BlockDefinitionId = row.BlockDefinitionId,
        Label = row.Label,
        FieldType = row.FieldType,
        DisplayOrder = row.DisplayOrder,
        IsRequired = row.IsRequired,
        OptionsJson = row.OptionsJson
    };

    private static BackupEntityRecord MapRecord(DynamicRecordRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        TemplateId = row.TemplateId,
        ExternalEntityId = row.ExternalEntityId,
        EntityType = row.EntityType,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    private static BackupBlockInstance MapBlockInstance(DynamicBlockInstanceRow row) => new()
    {
        Id = row.Id,
        EntityRecordId = row.EntityRecordId,
        BlockDefinitionId = row.BlockDefinitionId,
        Name = row.Name,
        DisplayOrder = row.DisplayOrder
    };

    private static BackupFieldValue MapFieldValue(DynamicFieldValueRow row) => new()
    {
        Id = row.Id,
        EntityRecordId = row.EntityRecordId,
        FieldDefinitionId = row.FieldDefinitionId,
        ValueJson = row.ValueJson,
        UpdatedAt = row.UpdatedAt
    };

    private static BackupBlockTemplate MapBlockTemplate(DynamicBlockTemplateRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        Name = row.Name,
        BlockName = row.BlockName,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    private static BackupBlockTemplateField MapBlockTemplateField(DynamicBlockTemplateFieldRow row) => new()
    {
        Id = row.Id,
        BlockTemplateId = row.BlockTemplateId,
        Label = row.Label,
        FieldType = row.FieldType,
        DisplayOrder = row.DisplayOrder,
        IsRequired = row.IsRequired,
        OptionsJson = row.OptionsJson
    };
}
