using SQLite;
using UltimateManager.Application.Abstractions;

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
        var template = new SqliteDynamicFormTemplateCatalog.TemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = entityType.Trim(),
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
        var clone = new SqliteDynamicFormTemplateCatalog.TemplateRow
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
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new SqliteDynamicFormTemplateCatalog.BlockRow
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Name,
                    DisplayOrder = sourceBlock.DisplayOrder
                };
                connection.Insert(block);

                foreach (var sourceField in sourceBlock.Fields)
                {
                    connection.Insert(new SqliteDynamicFormTemplateCatalog.FieldRow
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
            var template = connection.Find<SqliteDynamicFormTemplateCatalog.TemplateRow>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");
            if (connection.Table<RecordRow>().Any(record => record.TemplateId == templateId))
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche et ne peut pas être supprimé.");

            var blocks = connection.Table<SqliteDynamicFormTemplateCatalog.BlockRow>()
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

            connection.Delete(template);
        }, cancellationToken);
    }

    [Table("EntityRecords")]
    private sealed class RecordRow
    {
        [PrimaryKey] public Guid Id { get; set; }
        [Indexed] public Guid WorkspaceId { get; set; }
        [Indexed] public Guid TemplateId { get; set; }
    }
}
