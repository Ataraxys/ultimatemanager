using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms;

/// <summary>
/// SQLite adapter for dynamic-form read queries. It maps persistence rows to
/// Application DTOs and deliberately does not expose SQLite models upstream.
/// Existing table names and columns are preserved for on-device compatibility.
/// </summary>
public sealed class SqliteDynamicFormQueries : IDynamicFormQueries
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteDynamicFormQueries(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _initializationTask = new Lazy<Task>(InitializeSchemaAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task<IReadOnlyList<DynamicTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var templates = await connection.Table<DynamicTemplateRow>()
                .Where(x => x.WorkspaceId == _workspaceContext.WorkspaceId &&
                            (x.IsReusable || x.IsSystem) && x.OwnerClientId == null)
                .OrderBy(x => x.Name).ToListAsync();
            var blocks = await connection.Table<DynamicBlockRow>().ToListAsync();
            var fields = await connection.Table<DynamicFieldRow>().ToListAsync();
            return (templates, blocks, fields);
        }, cancellationToken);

        return snapshot.templates.Select(template => MapTemplate(
            template, snapshot.blocks.Where(x => x.TemplateId == template.Id), snapshot.fields)).ToList();
    }

    public async Task<DynamicTemplateDto?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var template = await connection.FindAsync<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                return (template: (DynamicTemplateRow?)null, blocks: new List<DynamicBlockRow>(), fields: new List<DynamicFieldRow>());
            var blocks = await connection.Table<DynamicBlockRow>()
                .Where(x => x.TemplateId == templateId).ToListAsync();
            var fields = await connection.Table<DynamicFieldRow>().ToListAsync();
            return (template, blocks, fields);
        }, cancellationToken);

        return snapshot.template is null ? null : MapTemplate(snapshot.template, snapshot.blocks, snapshot.fields);
    }

    public async Task<IReadOnlyList<DynamicBlockTemplateDto>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var templates = await connection.Table<DynamicBlockTemplateRow>()
                .Where(x => x.WorkspaceId == _workspaceContext.WorkspaceId)
                .OrderBy(x => x.Name)
                .ToListAsync();
            var fields = await connection.Table<DynamicBlockTemplateFieldRow>().ToListAsync();
            return (templates, fields);
        }, cancellationToken);

        return snapshot.templates.Select(template => new DynamicBlockTemplateDto(
            template.Id,
            template.Name,
            template.BlockName,
            snapshot.fields.Where(field => field.BlockTemplateId == template.Id)
                .OrderBy(field => field.DisplayOrder)
                .Select(field => new DynamicBlockTemplateFieldDto(
                    field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson))
                .ToArray()))
            .ToArray();
    }

    public async Task<DynamicRecordDto?> GetRecordForExternalEntityAsync(
        Guid externalEntityId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var recordId = await _database.ReadAsync(async connection =>
        {
            var record = await connection.Table<DynamicRecordRow>()
                .Where(x => x.WorkspaceId == _workspaceContext.WorkspaceId && x.ExternalEntityId == externalEntityId)
                .OrderByDescending(x => x.UpdatedAt).FirstOrDefaultAsync();
            return record?.Id;
        }, cancellationToken);
        return recordId is null ? null : await GetRecordAsync(recordId.Value, cancellationToken);
    }

    public async Task<DynamicRecordDto?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var record = await connection.FindAsync<DynamicRecordRow>(recordId);
            if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId)
                return (record: (DynamicRecordRow?)null, instances: new List<DynamicBlockInstanceRow>(),
                    definitions: new List<DynamicBlockRow>(), fields: new List<DynamicFieldRow>(),
                    values: new List<DynamicFieldValueRow>());

            var instances = await connection.Table<DynamicBlockInstanceRow>()
                .Where(x => x.EntityRecordId == recordId).ToListAsync();
            var definitions = await connection.Table<DynamicBlockRow>()
                .Where(x => x.TemplateId == record.TemplateId).ToListAsync();
            var fields = await connection.Table<DynamicFieldRow>().ToListAsync();
            var values = await connection.Table<DynamicFieldValueRow>()
                .Where(x => x.EntityRecordId == recordId).ToListAsync();
            return (record, instances, definitions, fields, values);
        }, cancellationToken);

        if (snapshot.record is null) return null;

        var blocks = snapshot.instances.OrderBy(x => x.DisplayOrder).Select(instance =>
        {
            var definition = snapshot.definitions.FirstOrDefault(x => x.Id == instance.BlockDefinitionId);
            var fields = definition is null ? Array.Empty<DynamicFieldDto>() :
                snapshot.fields.Where(x => x.BlockDefinitionId == definition.Id)
                    .OrderBy(x => x.DisplayOrder).Select(MapField).ToArray();
            var fieldIds = fields.Select(x => x.Id).ToHashSet();
            var values = snapshot.values.Where(x => fieldIds.Contains(x.FieldDefinitionId))
                .OrderBy(x => x.UpdatedAt)
                .ThenBy(x => x.Id)
                .Select(x => new DynamicFieldValueDto(x.FieldDefinitionId, x.ValueJson)).ToArray();
            return new DynamicBlockInstanceDto(
                instance.Id, instance.BlockDefinitionId, instance.Name, instance.DisplayOrder, fields, values);
        }).ToArray();

        return new DynamicRecordDto(snapshot.record.Id, snapshot.record.ExternalEntityId, snapshot.record.EntityType, blocks);
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private async Task InitializeSchemaAsync()
    {
        await _database.InitializeAsync();
        await _database.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<DynamicTemplateRow>();
            await connection.CreateTableAsync<DynamicBlockRow>();
            await connection.CreateTableAsync<DynamicFieldRow>();
            await connection.CreateTableAsync<DynamicRecordRow>();
            await connection.CreateTableAsync<DynamicBlockInstanceRow>();
            await connection.CreateTableAsync<DynamicFieldValueRow>();
            await connection.CreateTableAsync<DynamicBlockTemplateRow>();
            await connection.CreateTableAsync<DynamicBlockTemplateFieldRow>();
        });

        var recordColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityRecords"));
        if (recordColumns.All(column => column.Name != nameof(DynamicRecordRow.ExternalEntityId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityRecords ADD COLUMN ExternalEntityId TEXT NOT NULL DEFAULT ''"));

        var fieldColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("FieldDefinitions"));
        if (fieldColumns.All(column => column.Name != nameof(DynamicFieldRow.LogicalId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE FieldDefinitions ADD COLUMN LogicalId TEXT NOT NULL DEFAULT ''"));
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE FieldDefinitions SET LogicalId = Id WHERE LogicalId IS NULL OR LogicalId = ''"));

        var templateColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityTemplates"));
        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.OwnerClientId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN OwnerClientId TEXT NULL"));
        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.IsReusable)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsReusable INTEGER NOT NULL DEFAULT 1"));
        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.IsSystem)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsSystem INTEGER NOT NULL DEFAULT 0"));
    }

    private static DynamicTemplateDto MapTemplate(
        DynamicTemplateRow template, IEnumerable<DynamicBlockRow> blocks, IReadOnlyCollection<DynamicFieldRow> allFields)
    {
        var mappedBlocks = blocks.OrderBy(x => x.DisplayOrder).Select(block =>
            new DynamicBlockDto(block.Id, block.Name, block.DisplayOrder,
                allFields.Where(x => x.BlockDefinitionId == block.Id)
                    .OrderBy(x => x.DisplayOrder).Select(MapField).ToArray())).ToArray();
        return new DynamicTemplateDto(template.Id, template.Name, template.EntityType, template.OwnerClientId, template.IsSystem, template.IsReusable, mappedBlocks);
    }

    private static DynamicFieldDto MapField(DynamicFieldRow field) =>
        new(field.Id, field.LogicalId, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson);
}
