using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.Models;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// SQLite adapter for the read-only dynamic-form template catalog.
/// Persistence rows are private to Infrastructure and map the existing schema without DDL.
/// </summary>
public sealed class SqliteDynamicFormTemplateCatalog : IDynamicFormTemplateCatalog
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteDynamicFormTemplateCatalog(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<IReadOnlyList<DynamicFormTemplate>> GetAvailableAsync(
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;

        var rows = await _database.ReadAsync(connection => connection.Table<TemplateRow>()
            .Where(template => template.WorkspaceId == workspaceId &&
                               (template.IsReusable || template.IsSystem) &&
                               template.OwnerEntityId == null)
            .OrderBy(template => template.Name)
            .ToListAsync(), cancellationToken);

        var result = new List<DynamicFormTemplate>(rows.Count);
        foreach (var row in rows)
            result.Add(await LoadGraphAsync(row.Id, workspaceId, cancellationToken));

        return result;
    }

    public async Task<DynamicFormTemplate?> GetByIdAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;

        var row = await _database.ReadAsync(
            connection => connection.FindAsync<TemplateRow>(templateId),
            cancellationToken);

        if (row is null || row.WorkspaceId != workspaceId)
            return null;

        return await LoadGraphAsync(row.Id, workspaceId, cancellationToken);
    }

    private Task<DynamicFormTemplate> LoadGraphAsync(
        Guid templateId,
        Guid workspaceId,
        CancellationToken cancellationToken) =>
        _database.ReadAsync(async connection =>
        {
            var template = await connection.FindAsync<TemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");

            var blocks = await connection.Table<BlockRow>()
                .Where(block => block.TemplateId == template.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();

            var blockResults = new List<DynamicFormTemplateBlock>(blocks.Count);
            foreach (var block in blocks)
            {
                var fields = await connection.Table<FieldRow>()
                    .Where(field => field.BlockDefinitionId == block.Id)
                    .OrderBy(field => field.DisplayOrder)
                    .ToListAsync();

                blockResults.Add(new DynamicFormTemplateBlock(
                    block.Id,
                    block.Name,
                    block.DisplayOrder,
                    fields.Select(field => new DynamicFormTemplateField(
                        field.Id,
                        field.Label,
                        field.FieldType,
                        field.DisplayOrder,
                        field.OptionsJson)).ToArray()));
            }

            return new DynamicFormTemplate(
                template.Id,
                template.WorkspaceId,
                template.OwnerEntityId,
                template.OwnerEntityType,
                template.Name,
                template.EntityType,
                template.IsReusable,
                template.IsSystem,
                template.CreatedAt,
                template.UpdatedAt,
                blockResults);
        }, cancellationToken);

    [Table("EntityTemplates")]
    private sealed class TemplateRow
    {
        [PrimaryKey] public Guid Id { get; set; }
        [Indexed] public Guid WorkspaceId { get; set; }
        public Guid? OwnerEntityId { get; set; }
        public string OwnerEntityType { get; set; } = string.Empty;
        public bool IsReusable { get; set; }
        public bool IsSystem { get; set; }
        public string Name { get; set; } = string.Empty;
        public string EntityType { get; set; } = "Entity";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    [Table("BlockDefinitions")]
    private sealed class BlockRow
    {
        [PrimaryKey] public Guid Id { get; set; }
        [Indexed] public Guid TemplateId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
    }

    [Table("FieldDefinitions")]
    private sealed class FieldRow
    {
        [PrimaryKey] public Guid Id { get; set; }
        [Indexed] public Guid BlockDefinitionId { get; set; }
        public string Label { get; set; } = string.Empty;
        public FieldType FieldType { get; set; }
        public int DisplayOrder { get; set; }
        public string OptionsJson { get; set; } = "[]";
    }
}
