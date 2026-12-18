using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Workspace-scoped SQLite persistence for reusable dynamic-form block templates.
/// </summary>
public sealed class SqliteDynamicFormBlockTemplateRepository : IDynamicFormBlockTemplateRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteDynamicFormBlockTemplateRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<IReadOnlyList<DynamicFormBlockTemplate>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        return await _database.ReadAsync(async connection =>
        {
            var templates = await connection.Table<BlockTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId)
                .OrderBy(item => item.Name).ToListAsync();
            var result = new List<DynamicFormBlockTemplate>(templates.Count);
            foreach (var template in templates)
            {
                var fields = await connection.Table<BlockTemplateFieldRow>()
                    .Where(field => field.BlockTemplateId == template.Id)
                    .OrderBy(field => field.DisplayOrder).ToListAsync();
                result.Add(ToApplication(template, fields));
            }
            return (IReadOnlyList<DynamicFormBlockTemplate>)result;
        }, cancellationToken);
    }

    public async Task<DynamicFormBlockTemplate?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        return await _database.ReadAsync(async connection =>
        {
            var template = await connection.FindAsync<BlockTemplateRow>(id);
            if (template is null || template.WorkspaceId != workspaceId) return null;
            var fields = await connection.Table<BlockTemplateFieldRow>()
                .Where(field => field.BlockTemplateId == id)
                .OrderBy(field => field.DisplayOrder).ToListAsync();
            return ToApplication(template, fields);
        }, cancellationToken);
    }

    public async Task<DynamicFormBlockTemplate> SaveAsync(
        string name, string blockName, IReadOnlyList<DynamicFormBlockTemplateField> fields,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle de bloc est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName))
            throw new ArgumentException("Le nom du bloc est requis.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);

        var now = DateTime.UtcNow;
        var template = new BlockTemplateRow
        {
            Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(), BlockName = blockName.Trim(), CreatedAt = now, UpdatedAt = now
        };

        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var source in fields.OrderBy(field => field.DisplayOrder))
            {
                connection.Insert(new BlockTemplateFieldRow
                {
                    Id = Guid.NewGuid(), BlockTemplateId = template.Id,
                    Label = source.Label, FieldType = (int)source.FieldType,
                    DisplayOrder = source.DisplayOrder, OptionsJson = source.OptionsJson ?? "[]"
                });
            }
        }, cancellationToken);

        return await GetAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    }

    public async Task<DynamicFormBlockTemplateBlock> AddToTemplateAsync(
        Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicFormBlockTemplateBlock? created = null;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var target = connection.Find<EntityTemplateRow>(templateId);
            if (target is null || target.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle de fiche cible est introuvable dans cet espace de travail.");
            if (target.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            var source = connection.Find<BlockTemplateRow>(blockTemplateId);
            if (source is null || source.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable dans cet espace de travail.");

            var sourceFields = connection.Table<BlockTemplateFieldRow>()
                .Where(field => field.BlockTemplateId == source.Id)
                .OrderBy(field => field.DisplayOrder).ToList();

            var block = new BlockDefinitionRow
            {
                Id = Guid.NewGuid(), TemplateId = target.Id, Name = source.BlockName,
                DisplayOrder = connection.Table<BlockDefinitionRow>()
                    .Where(item => item.TemplateId == target.Id).Count()
            };
            connection.Insert(block);

            var createdFields = new List<DynamicFormBlockTemplateField>(sourceFields.Count);
            foreach (var sourceField in sourceFields)
            {
                var field = new FieldDefinitionRow
                {
                    Id = Guid.NewGuid(), BlockDefinitionId = block.Id, TemplateId = templateId,
                    Label = sourceField.Label, FieldType = sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder, OptionsJson = sourceField.OptionsJson
                };
                connection.Insert(field);
                createdFields.Add(new DynamicFormBlockTemplateField(
                    field.Id, field.Label, (FieldType)field.FieldType, field.DisplayOrder, field.OptionsJson));
            }

            target.UpdatedAt = DateTime.UtcNow;
            connection.Update(target);
            created = new DynamicFormBlockTemplateBlock(
                block.Id, block.TemplateId, block.Name, block.DisplayOrder, createdFields);
        }, cancellationToken);

        return created ?? throw new InvalidOperationException("Le bloc créé est introuvable.");
    }

    private static DynamicFormBlockTemplate ToApplication(
        BlockTemplateRow template, IReadOnlyList<BlockTemplateFieldRow> fields) =>
        new(template.Id, template.WorkspaceId, template.Name, template.BlockName, template.CreatedAt, template.UpdatedAt,
            fields.Select(field => new DynamicFormBlockTemplateField(
                field.Id, field.Label, (FieldType)field.FieldType, field.DisplayOrder, field.OptionsJson)).ToList());
}
