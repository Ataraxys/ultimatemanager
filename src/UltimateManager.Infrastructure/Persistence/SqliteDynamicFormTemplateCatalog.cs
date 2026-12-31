using System.Text.Json;
using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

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

        var rows = await _database.ReadAsync(connection => connection.Table<EntityTemplateRow>()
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
            connection => connection.FindAsync<EntityTemplateRow>(templateId),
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
            var template = await connection.FindAsync<EntityTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");

            var blocks = await connection.Table<BlockDefinitionRow>()
                .Where(block => block.TemplateId == template.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();

            var blockResults = new List<DynamicFormTemplateBlock>(blocks.Count);
            foreach (var block in blocks)
            {
                var fields = await connection.Table<FieldDefinitionRow>()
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
                        (FieldType)field.FieldType,
                        field.DisplayOrder,
                        field.OptionsJson,
                        field.SourceFieldDefinitionId)).ToArray()));
            }

            var standaloneFields = await connection.Table<FieldDefinitionRow>()
                .Where(field => field.TemplateId == template.Id && field.BlockDefinitionId == null)
                .OrderBy(field => field.DisplayOrder)
                .ToListAsync();
            var standaloneFieldResults = standaloneFields.Select(field => new DynamicFormTemplateField(
                field.Id, field.Label, (FieldType)field.FieldType, field.DisplayOrder, field.OptionsJson, field.SourceFieldDefinitionId)).ToArray();

            DynamicFormTemplatePageLayout? layout = null;
            if (!string.IsNullOrWhiteSpace(template.PageLayoutJson))
            {
                try
                {
                    layout = JsonSerializer.Deserialize<DynamicFormTemplatePageLayout>(template.PageLayoutJson);
                }
                catch (JsonException)
                {
                    throw new InvalidDataException(
                        $"La composition des pages du modèle '{template.Name}' est invalide.");
                }
            }

            var pages = layout?.Pages?.OrderBy(page => page.DisplayOrder).ToList() ?? [];
            if (pages.Count == 0)
                pages.Add(new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, []));

            // Older creation paths still add blocks through the legacy structure API.
            // Keep those blocks visible until every editor writes page composition explicitly.
            var referencedBlockIds = pages.SelectMany(page => page.Items)
                .Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                               item.BlockId.HasValue)
                .Select(item => item.BlockId!.Value)
                .ToHashSet();
            var firstPage = pages[0];
            var firstPageItems = firstPage.Items.ToList();
            foreach (var block in blockResults.Where(block => !referencedBlockIds.Contains(block.Id)))
            {
                firstPageItems.Add(new DynamicFormTemplatePageItem(
                    "Block", block.Id, null, firstPageItems.Count));
            }
            pages[0] = firstPage with { Items = firstPageItems };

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
                blockResults,
                pages,
                standaloneFieldResults);
        }, cancellationToken);

}
