using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>SQLite adapter for reusable Contact template creation.</summary>
public sealed class SqliteContactTemplateRepository : IContactTemplateRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<Guid> SaveReusableAsync(
        Guid workspaceId,
        string name,
        ReusableContactTemplateDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Blocks);

        var templateId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var templateRow = new EntityTemplateRow
            {
                Id = templateId,
                WorkspaceId = workspaceId,
                OwnerEntityId = null,
                OwnerEntityType = string.Empty,
                IsReusable = true,
                IsSystem = false,
                Name = name.Trim(),
                EntityType = string.IsNullOrWhiteSpace(definition.EntityType) ? "Client" : definition.EntityType.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };
            connection.Insert(templateRow);
            var blockIds = new Dictionary<Guid, Guid>();
            var fieldIds = new Dictionary<Guid, Guid>();

            foreach (var sourceBlock in definition.Blocks.OrderBy(item => item.DisplayOrder))
            {
                ArgumentNullException.ThrowIfNull(sourceBlock);
                var blockId = Guid.NewGuid();
                blockIds[sourceBlock.SourceId] = blockId;
                connection.Insert(new BlockDefinitionRow
                {
                    Id = blockId,
                    TemplateId = templateId,
                    Name = sourceBlock.Name?.Trim() ?? string.Empty,
                    DisplayOrder = sourceBlock.DisplayOrder
                });
                foreach (var field in sourceBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    ArgumentNullException.ThrowIfNull(field);
                    var fieldId = Guid.NewGuid();
                    fieldIds[field.SourceId] = fieldId;
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = fieldId,
                        BlockDefinitionId = blockId,
                        TemplateId = templateId,
                        Label = field.Label?.Trim() ?? string.Empty,
                        FieldType = (int)field.FieldType,
                        DisplayOrder = field.DisplayOrder,
                        OptionsJson = field.OptionsJson ?? "[]"
                    });
                }
            }

            foreach (var field in definition.StandaloneFields ?? [])
            {
                var fieldId = Guid.NewGuid();
                fieldIds[field.SourceId] = fieldId;
                connection.Insert(new FieldDefinitionRow
                {
                    Id = fieldId,
                    BlockDefinitionId = null,
                    TemplateId = templateId,
                    Label = field.Label?.Trim() ?? string.Empty,
                    FieldType = (int)field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson ?? "[]"
                });
            }

            IReadOnlyList<DynamicFormTemplatePage> sourcePages = definition.Pages is { Count: > 0 }
                ? definition.Pages
                : [new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0,
                    blockIds.Keys.Select((id, index) => new DynamicFormTemplatePageItem("Block", id, null, index))
                        .Concat((definition.StandaloneFields ?? []).Select((field, index) =>
                            new DynamicFormTemplatePageItem("Field", null, field.SourceId, blockIds.Count + index)))
                        .ToArray())];
            var pages = sourcePages.OrderBy(page => page.DisplayOrder).Select((page, index) =>
                new DynamicFormTemplatePage(Guid.NewGuid(), page.Title, index,
                    page.Items.Select(item => item with
                    {
                        BlockId = item.BlockId is Guid sourceBlockId && blockIds.TryGetValue(sourceBlockId, out var blockId)
                            ? blockId : null,
                        FieldId = item.FieldId is Guid sourceFieldId && fieldIds.TryGetValue(sourceFieldId, out var fieldId)
                            ? fieldId : null
                    }).Where(item => item.BlockId is not null || item.FieldId is not null).ToArray())).ToArray();
            templateRow.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(pages));
            connection.Update(templateRow);
        }, cancellationToken);
        return templateId;
    }
}