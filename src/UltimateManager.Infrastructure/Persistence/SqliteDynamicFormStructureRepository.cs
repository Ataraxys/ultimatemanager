using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// SQLite implementation of dynamic-form structure creation.
/// All persisted row types remain private to Infrastructure.
/// </summary>
public sealed class SqliteDynamicFormStructureRepository : IDynamicFormStructureRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteDynamicFormStructureRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<DynamicFormStructureBlock> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var template = await _database.ReadAsync(
            connection => connection.FindAsync<EntityTemplateRow>(templateId),
            cancellationToken);

        EnsureEditableTemplate(template, workspaceId);

        var block = new BlockDefinitionRow
        {
            Id = Guid.NewGuid(),
            TemplateId = templateId,
            Name = name?.Trim() ?? string.Empty,
            DisplayOrder = 0
        };

        await _database.ExecuteTransactionAsync(transaction =>
        {
            var currentTemplate = transaction.Find<EntityTemplateRow>(templateId);
            EnsureEditableTemplate(currentTemplate, workspaceId);

            block.DisplayOrder = transaction.Table<BlockDefinitionRow>()
                .Where(item => item.TemplateId == templateId)
                .Count();
            transaction.Insert(block);
            TouchTemplate(transaction, templateId, workspaceId);
        }, cancellationToken);

        return new DynamicFormStructureBlock(block.Id, block.TemplateId, block.Name, block.DisplayOrder);
    }

    public async Task<DynamicFormStructureField> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var block = await _database.ReadAsync(
            connection => connection.FindAsync<BlockDefinitionRow>(blockId),
            cancellationToken);
        var template = block is null
            ? null
            : await _database.ReadAsync(
                connection => connection.FindAsync<EntityTemplateRow>(block.TemplateId),
                cancellationToken);

        EnsureEditableTemplate(template, workspaceId);
        if (block is null)
            throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");

        var field = new FieldDefinitionRow
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = block.Id,
            Label = label?.Trim() ?? string.Empty,
            FieldType = (int)fieldType,
            DisplayOrder = 0,
            OptionsJson = "[]"
        };

        await _database.ExecuteTransactionAsync(transaction =>
        {
            var currentBlock = transaction.Find<BlockDefinitionRow>(blockId);
            var currentTemplate = currentBlock is null
                ? null
                : transaction.Find<EntityTemplateRow>(currentBlock.TemplateId);

            EnsureEditableTemplate(currentTemplate, workspaceId);
            if (currentBlock is null)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");

            field.DisplayOrder = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == blockId)
                .Count();
            transaction.Insert(field);
            TouchTemplate(transaction, currentTemplate!.Id, workspaceId);
        }, cancellationToken);

        return new DynamicFormStructureField(
            field.Id,
            field.BlockDefinitionId,
            field.Label,
            (FieldType)field.FieldType,
            field.DisplayOrder,
            field.OptionsJson);
    }

    private static void EnsureEditableTemplate(EntityTemplateRow? template, Guid workspaceId)
    {
        if (template is null || template.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        if (template.IsSystem)
            throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
    }

    private static void TouchTemplate(SQLiteConnection connection, Guid templateId, Guid workspaceId)
    {
        var template = connection.Find<EntityTemplateRow>(templateId);
        if (template is null || template.WorkspaceId != workspaceId)
            return;

        template.UpdatedAt = DateTime.UtcNow;
        connection.Update(template);
    }
}
