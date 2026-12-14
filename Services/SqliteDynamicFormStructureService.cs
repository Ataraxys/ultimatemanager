using SQLite;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns transactional mutations of template structure (blocks and fields).
/// It shares the application database coordinator and workspace boundary.
/// </summary>
internal sealed class SqliteDynamicFormStructureService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;

    public SqliteDynamicFormStructureService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _getTemplate = getTemplate;
    }

    private Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _ensureInitialized(cancellationToken);

    private void TouchTemplate(SQLiteConnection connection, Guid templateId)
    {
        var template = connection.Find<EntityTemplate>(templateId);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            return;

        template.UpdatedAt = DateTime.UtcNow;
        connection.Update(template);
    }

    internal async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<BlockTemplate>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(item => item.Name)
            .ToListAsync(), cancellationToken);
        var result = new List<BlockTemplateDefinition>(templates.Count);
        foreach (var template in templates)
        {
            var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
                .Where(field => field.BlockTemplateId == template.Id)
                .OrderBy(field => field.DisplayOrder)
                .ToListAsync(), cancellationToken);
            result.Add(new BlockTemplateDefinition { Template = template, Fields = fields });
        }
        return result;
    }

    internal async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<BlockTemplate>(blockTemplateId), cancellationToken);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return null;
        var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
            .Where(field => field.BlockTemplateId == template.Id)
            .OrderBy(field => field.DisplayOrder)
            .ToListAsync(), cancellationToken);
        return new BlockTemplateDefinition { Template = template, Fields = fields };
    }

    internal async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom du modèle de bloc est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName)) throw new ArgumentException("Le nom du bloc est requis.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);
        var now = DateTime.UtcNow;
        var template = new BlockTemplate { Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, Name = name.Trim(), BlockName = blockName.Trim(), CreatedAt = now, UpdatedAt = now };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var sourceField in fields.OrderBy(field => field.DisplayOrder))
                connection.Insert(new BlockTemplateField { Id = Guid.NewGuid(), BlockTemplateId = template.Id, Label = sourceField.Label, FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder, OptionsJson = sourceField.OptionsJson });
        }, cancellationToken);
        return await GetBlockTemplateAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    }

    internal async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        var target = await _getTemplate(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche cible est introuvable.");
        if (target.Template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var source = await GetBlockTemplateAsync(blockTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");
        var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = target.Template.Id, Name = source.Template.BlockName, DisplayOrder = 0 };
        var createdFields = new List<FieldDefinition>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>().Where(item => item.TemplateId == target.Template.Id).Count();
            connection.Insert(block);
            foreach (var sourceField in source.Fields.OrderBy(field => field.DisplayOrder))
            {
                var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = sourceField.Label, FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder, OptionsJson = sourceField.OptionsJson };
                connection.Insert(field);
                createdFields.Add(field);
            }
            TouchTemplate(connection, target.Template.Id);
        }, cancellationToken);
        return new BlockDefinitionModel { Block = block, Fields = createdFields };
    }

}
