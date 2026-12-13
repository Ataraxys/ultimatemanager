using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns the lifecycle of reusable dynamic-form templates.
/// Keeps template creation, cloning and deletion out of the service facade.
/// </summary>
internal sealed class SqliteDynamicFormTemplateService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;
    private readonly Func<EntityTemplate, CancellationToken, Task<TemplateDefinition>> _loadTemplate;

    public SqliteDynamicFormTemplateService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        Func<EntityTemplate, CancellationToken, Task<TemplateDefinition>> loadTemplate)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _getTemplate = getTemplate;
        _loadTemplate = loadTemplate;
    }

    internal async Task<TemplateDefinition> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));

        var source = await _getTemplate(sourceTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le template source est introuvable.");
        var now = DateTime.UtcNow;
        var clone = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = source.Template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(clone);
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Block.Name,
                    DisplayOrder = sourceBlock.Block.DisplayOrder
                };
                connection.Insert(block);
                foreach (var sourceField in sourceBlock.Fields)
                {
                    connection.Insert(new FieldDefinition
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = block.Id,
                        Label = sourceField.Label,
                        FieldType = sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson
                    });
                }
            }
        }, cancellationToken);

        return await _getTemplate(clone.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template cloné est introuvable.");
    }

    internal async Task<TemplateDefinition> CreateTemplateAsync(
        string name,
        string entityType = "Entity",
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Le type d’entité est requis.", nameof(entityType));

        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            EntityType = entityType.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(template), cancellationToken);
        return await _loadTemplate(template, cancellationToken);
    }

    internal async Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");
            if (connection.Table<EntityRecord>().Any(record => record.TemplateId == templateId))
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche et ne peut pas être supprimé.");

            DeleteTemplateDefinitions(connection, templateId);
            connection.Delete(template);
        }, cancellationToken);
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .ToList();
        foreach (var block in blocks)
        {
            connection.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                block.TemplateId,
                block.Id);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
        }
    }
}
