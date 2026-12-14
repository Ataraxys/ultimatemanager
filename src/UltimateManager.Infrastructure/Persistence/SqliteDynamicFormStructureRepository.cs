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
        var normalizedName = name?.Trim() ?? string.Empty;

        return await _database.ReadAsync(async connection =>
        {
            var template = await connection.FindAsync<EntityTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            var block = new BlockDefinitionRow
            {
                Id = Guid.NewGuid(),
                TemplateId = template.Id,
                Name = normalizedName,
                DisplayOrder = 0
            };

            await _database.ExecuteTransactionAsync(transaction =>
            {
                block.DisplayOrder = transaction.Table<BlockDefinitionRow>()
                    .Where(item => item.TemplateId == template.Id)
                    .Count();
                transaction.Insert(block);
                TouchTemplate(transaction, template.Id, workspaceId);
            }, cancellationToken);

            return new DynamicFormStructureBlock(block.Id, block.TemplateId, block.Name, block.DisplayOrder);
        }, cancellationToken);
    }

    public async Task<DynamicFormStructureField> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var normalizedLabel = label?.Trim() ?? string.Empty;

        return await _database.ReadAsync(async connection =>
        {
            var block = await connection.FindAsync<BlockDefinitionRow>(blockId);
            var template = block is null
                ? null
                : await connection.FindAsync<EntityTemplateRow>(block.TemplateId);

            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            var field = new FieldDefinitionRow
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = block.Id,
                Label = normalizedLabel,
                FieldType = (int)fieldType,
                DisplayOrder = 0,
                OptionsJson = "[]"
            };

            await _database.ExecuteTransactionAsync(transaction =>
            {
                field.DisplayOrder = transaction.Table<FieldDefinitionRow>()
                    .Where(item => item.BlockDefinitionId == block.Id)
                    .Count();
                transaction.Insert(field);
                TouchTemplate(transaction, template.Id, workspaceId);
            }, cancellationToken);

            return new DynamicFormStructureField(
                field.Id,
                field.BlockDefinitionId,
                field.Label,
                (FieldType)field.FieldType,
                field.DisplayOrder,
                field.OptionsJson);
        }, cancellationToken);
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
