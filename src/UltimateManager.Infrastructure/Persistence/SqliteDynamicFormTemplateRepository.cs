using System.Text.Json;
using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Lists.Rows;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Writes generic dynamic-form templates using Infrastructure-owned SQLite rows.
/// Reads are delegated to the existing catalog so the mapping stays centralized.
/// </summary>
public sealed class SqliteDynamicFormTemplateRepository : IDynamicFormTemplateRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IDynamicFormTemplateCatalog _catalog;

    public SqliteDynamicFormTemplateRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog catalog)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    public async Task<DynamicFormTemplate> CreateAsync(
        string name,
        string entityType,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Le type d’entité est requis.", nameof(entityType));

        var now = DateTime.UtcNow;
        var template = new EntityTemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = entityType.Trim(),
            PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout([
                new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, [])])),
            CreatedAt = now,
            UpdatedAt = now
        };

        await _database.ExecuteWriteAsync(
            connection => connection.InsertAsync(template),
            cancellationToken);

        return await _catalog.GetByIdAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle créé est introuvable.");
    }

    public async Task<DynamicFormTemplate> CloneAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));

        var source = await _catalog.GetByIdAsync(sourceTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le template source est introuvable.");

        var now = DateTime.UtcNow;
        var clone = new EntityTemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = source.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(clone);
            var blockIds = new Dictionary<Guid, Guid>();
            var fieldIds = new Dictionary<Guid, Guid>();
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new BlockDefinitionRow
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Name,
                    DisplayOrder = sourceBlock.DisplayOrder
                };
                blockIds[sourceBlock.Id] = block.Id;
                connection.Insert(block);

                foreach (var sourceField in sourceBlock.Fields)
                {
                    var clonedFieldId = Guid.NewGuid();
                    fieldIds[sourceField.Id] = clonedFieldId;
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = clonedFieldId,
                        BlockDefinitionId = block.Id,
                        TemplateId = clone.Id,
                        SourceFieldDefinitionId = sourceField.SourceFieldDefinitionId ?? sourceField.Id,
                        Label = sourceField.Label,
                        FieldType = (int)sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson
                    });
                }
            }

            foreach (var sourceField in source.StandaloneFields ?? [])
            {
                var clonedFieldId = Guid.NewGuid();
                fieldIds[sourceField.Id] = clonedFieldId;
                connection.Insert(new FieldDefinitionRow
                {
                    Id = clonedFieldId,
                    BlockDefinitionId = null,
                    TemplateId = clone.Id,
                    SourceFieldDefinitionId = sourceField.Id,
                    Label = sourceField.Label,
                    FieldType = (int)sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    OptionsJson = sourceField.OptionsJson
                });
            }

            var pages = source.Pages ?? [];
            clone.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(
                pages.Select(page => new DynamicFormTemplatePage(
                    Guid.NewGuid(), page.Title, page.DisplayOrder,
                    page.Items.Select(item => new DynamicFormTemplatePageItem(
                        item.Type,
                        item.BlockId is Guid sourceBlockId && blockIds.TryGetValue(sourceBlockId, out var clonedBlockId)
                            ? clonedBlockId : null,
                        item.FieldId is Guid sourceFieldId && fieldIds.TryGetValue(sourceFieldId, out var clonedFieldId)
                            ? clonedFieldId : null,
                        item.DisplayOrder,
                        item.ObjectId,
                        item.ObjectKey)).ToArray())).ToArray()));
            connection.Update(clone);
        }, cancellationToken);

        return await _catalog.GetByIdAsync(clone.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template cloné est introuvable.");
    }

    public async Task DeleteAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");
            if (connection.Table<ListDefinitionRow>().Any(list =>
                    list.WorkspaceId == _workspaceContext.WorkspaceId && list.RecordTemplateId == templateId) ||
                connection.Table<ListTemplateRow>().Any(listTemplate =>
                    listTemplate.WorkspaceId == _workspaceContext.WorkspaceId && listTemplate.RecordTemplateId == templateId))
                throw new InvalidOperationException("Ce modèle de fiche est utilisé par une liste ou un modèle de liste et ne peut pas être supprimé.");
            if (connection.Table<EntityRecordRow>().Any(record => record.TemplateId == templateId))
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche et ne peut pas être supprimé.");

            var blockReferenceCount = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM BlockInstances bi " +
                "INNER JOIN BlockDefinitions bd ON bd.Id = bi.BlockDefinitionId " +
                "WHERE bd.TemplateId = ?",
                templateId);
            var fieldReferenceCount = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM FieldValues fv " +
                "INNER JOIN FieldDefinitions fd ON fd.Id = fv.FieldDefinitionId " +
                "WHERE fd.TemplateId = ?",
                templateId);
            if (blockReferenceCount > 0 || fieldReferenceCount > 0)
                throw new InvalidOperationException(
                    "Ce modèle possède encore des références de fiche ou des valeurs. " +
                    "La suppression est refusée pour protéger les données associées.");

            var blocks = connection.Table<BlockDefinitionRow>()
                .Where(block => block.TemplateId == templateId)
                .ToList();
            foreach (var block in blocks)
            {
                connection.Execute(
                    "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                    "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                    templateId,
                    block.Id);
                connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
                connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
                connection.Delete(block);
            }

            connection.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE TemplateId = ?)",
                templateId, templateId);
            connection.Execute("DELETE FROM FieldDefinitions WHERE TemplateId = ?", templateId);
            connection.Delete(template);
        }, cancellationToken);
    }

}
