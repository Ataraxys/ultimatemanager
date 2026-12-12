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

    public SqliteDynamicFormQueries(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
    }

    public async Task<IReadOnlyList<DynamicTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var templates = await connection.Table<DynamicTemplateRow>()
                .Where(x => x.WorkspaceId == _workspaceContext.WorkspaceId &&
                            (x.IsReusable || x.IsSystem) && x.OwnerClientId == null)
                .OrderBy(x => x.Name)
                .ToListAsync();
            var blocks = await connection.Table<DynamicBlockRow>().ToListAsync();
            var fields = await connection.Table<DynamicFieldRow>().ToListAsync();
            return (templates, blocks, fields);
        }, cancellationToken);

        return snapshot.templates.Select(template => MapTemplate(
            template,
            snapshot.blocks.Where(x => x.TemplateId == template.Id),
            snapshot.fields)).ToList();
    }

    public async Task<DynamicTemplateDto?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var template = await connection.FindAsync<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                return (template: null, blocks: new List<DynamicBlockRow>(), fields: new List<DynamicFieldRow>());
            var blocks = await connection.Table<DynamicBlockRow>()
                .Where(x => x.TemplateId == templateId).ToListAsync();
            var blockIds = blocks.Select(x => x.Id).ToArray();
            var fields = blockIds.Length == 0
                ? new List<DynamicFieldRow>()
                : await connection.Table<DynamicFieldRow>().ToListAsync();
            return (template, blocks, fields);
        }, cancellationToken);

        return snapshot.template is null
            ? null
            : MapTemplate(snapshot.template, snapshot.blocks, snapshot.fields);
    }

    public async Task<DynamicRecordDto?> GetRecordForExternalEntityAsync(
        Guid externalEntityId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var recordId = await _database.ReadAsync(async connection =>
        {
            var record = await connection.Table<DynamicRecordRow>()
                .Where(x => x.WorkspaceId == _workspaceContext.WorkspaceId &&
                            x.ExternalEntityId == externalEntityId)
                .OrderByDescending(x => x.UpdatedAt)
                .FirstOrDefaultAsync();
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
                return (record: null, instances: new List<DynamicBlockInstanceRow>(),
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

        if (snapshot.record is null)
            return null;

        var blocks = snapshot.instances
            .OrderBy(x => x.DisplayOrder)
            .Select(instance =>
            {
                var definition = snapshot.definitions.FirstOrDefault(x => x.Id == instance.BlockDefinitionId);
                var fields = definition is null
                    ? []
                    : snapshot.fields.Where(x => x.BlockDefinitionId == definition.Id)
                        .OrderBy(x => x.DisplayOrder).Select(MapField).ToArray();
                var values = snapshot.values.Where(x => fields.Any(field => field.Id == x.FieldDefinitionId))
                    .Select(x => new DynamicFieldValueDto(x.FieldDefinitionId, x.ValueJson)).ToArray();
                return new DynamicBlockInstanceDto(
                    instance.Id, instance.BlockDefinitionId, instance.Name, instance.DisplayOrder, fields, values);
            }).ToArray();

        return new DynamicRecordDto(snapshot.record.Id, snapshot.record.ExternalEntityId,
            snapshot.record.EntityType, blocks);
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.InitializeAsync(cancellationToken);
    }

    private static DynamicTemplateDto MapTemplate(
        DynamicTemplateRow template,
        IEnumerable<DynamicBlockRow> blocks,
        IReadOnlyCollection<DynamicFieldRow> allFields)
    {
        var mappedBlocks = blocks.OrderBy(x => x.DisplayOrder).Select(block =>
            new DynamicBlockDto(block.Id, block.Name, block.DisplayOrder,
                allFields.Where(x => x.BlockDefinitionId == block.Id)
                    .OrderBy(x => x.DisplayOrder).Select(MapField).ToArray())).ToArray();
        return new DynamicTemplateDto(template.Id, template.Name, template.EntityType, mappedBlocks);
    }

    private static DynamicFieldDto MapField(DynamicFieldRow field) =>
        new(field.Id, field.LogicalId, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson);
}
