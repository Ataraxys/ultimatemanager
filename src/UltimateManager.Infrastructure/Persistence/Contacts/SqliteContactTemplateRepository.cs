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

    private static void ValidateDefinition(ReusableContactTemplateDefinition definition)
    {
        if (!string.Equals(definition.EntityType?.Trim(), "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Un modèle réutilisable de contact doit être de type Client.");

        var blocks = definition.Blocks;
        if (blocks.Any(block => block is null ||
                block.SourceId == Guid.Empty ||
                block.Name is null ||
                block.Fields is null))
            throw new InvalidOperationException("La structure du modèle contient un bloc invalide.");

        var blockIds = blocks.Select(block => block.SourceId).ToHashSet();
        if (blockIds.Count != blocks.Count)
            throw new InvalidOperationException("La structure du modèle contient des identifiants de blocs dupliqués.");

        var blockFields = blocks.SelectMany(block => block.Fields).ToList();
        if (blockFields.Any(field => field is null || field.SourceId == Guid.Empty ||
                field.Label is null || field.SourceIdentityId == Guid.Empty ||
                !Enum.IsDefined(typeof(UltimateManager.Domain.Enums.FieldType), field.FieldType)))
            throw new InvalidOperationException("La structure du modèle contient un champ invalide.");

        var standaloneFields = definition.StandaloneFields ?? [];
        if (standaloneFields.Any(field => field is null || field.SourceId == Guid.Empty ||
                field.Label is null || field.SourceIdentityId == Guid.Empty ||
                !Enum.IsDefined(typeof(UltimateManager.Domain.Enums.FieldType), field.FieldType)))
            throw new InvalidOperationException("La structure du modèle contient un champ autonome invalide.");

        var allFieldIds = blockFields.Concat(standaloneFields).Select(field => field.SourceId).ToList();
        if (allFieldIds.Distinct().Count() != allFieldIds.Count)
            throw new InvalidOperationException("La structure du modèle contient des identifiants de champs dupliqués.");

        var sourceIdentityIds = blockFields.Concat(standaloneFields)
            .Select(field => field.SourceIdentityId ?? field.SourceId).ToList();
        if (sourceIdentityIds.Distinct().Count() != sourceIdentityIds.Count)
            throw new InvalidOperationException("La structure du modèle contient plusieurs champs partageant la même identité source.");

        if (definition.Pages is null)
            return;

        var pageIds = new HashSet<Guid>();
        var placedBlockIds = new HashSet<Guid>();
        var placedFieldIds = new HashSet<Guid>();
        foreach (var page in definition.Pages)
        {
            if (page is null || page.Id == Guid.Empty || !pageIds.Add(page.Id) ||
                string.IsNullOrWhiteSpace(page.Title) || page.Items is null)
                throw new InvalidOperationException("La structure des pages du modèle est invalide.");

            foreach (var item in page.Items)
            {
                if (item is null)
                    throw new InvalidOperationException("Une page contient un élément invalide.");

                var validBlock = item.BlockId is Guid blockId && blockIds.Contains(blockId);
                var validField = item.FieldId is Guid fieldId && allFieldIds.Contains(fieldId);
                var isBlockItem = string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase);
                var isFieldItem = string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase);
                var isListItem = string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase);
                var validList = item.ObjectKey is "agenda-widget" or "agenda" &&
                                item.BlockId is null && item.FieldId is null;

                if ((isBlockItem && (!validBlock || item.FieldId is not null)) ||
                    (isFieldItem && (!validField || item.BlockId is not null)) ||
                    (isListItem && !validList) ||
                    (!isBlockItem && !isFieldItem && !isListItem))
                    throw new InvalidOperationException("Une page référence un bloc, un champ ou une liste intégrée invalide.");

                if ((isBlockItem && !placedBlockIds.Add(item.BlockId!.Value)) ||
                    (isFieldItem && !placedFieldIds.Add(item.FieldId!.Value)))
                    throw new InvalidOperationException("Un bloc ou un champ ne peut apparaître qu’une seule fois dans la disposition des pages.");
            }
        }
    }

    public async Task<Guid> SaveReusableAsync(
        Guid workspaceId,
        string name,
        ReusableContactTemplateDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (definition?.SourceTemplateId == Guid.Empty)
            throw new ArgumentException("L’identifiant du template source est invalide.", nameof(definition));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Blocks);
        ValidateDefinition(definition);

        var templateId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var sourceFieldIdentities = new Dictionary<Guid, Guid>();
            if (definition.SourceTemplateId is Guid sourceTemplateId)
            {
                var sourceTemplate = connection.Find<EntityTemplateRow>(sourceTemplateId);
                if (sourceTemplate is null || sourceTemplate.WorkspaceId != workspaceId ||
                    sourceTemplate.OwnerEntityId is null ||
                    !string.Equals(sourceTemplate.OwnerEntityType, "Client", StringComparison.Ordinal) ||
                    sourceTemplate.IsReusable || sourceTemplate.IsSystem ||
                    !string.Equals(sourceTemplate.EntityType, "Client", StringComparison.Ordinal))
                    throw new InvalidOperationException("Le template source doit être une fiche privée Client du Workspace actif.");

                var sourceBlocks = connection.Table<BlockDefinitionRow>()
                    .Where(block => block.TemplateId == sourceTemplateId)
                    .ToDictionary(block => block.Id);
                var sourceFields = connection.Table<FieldDefinitionRow>()
                    .Where(field => field.TemplateId == sourceTemplateId)
                    .ToDictionary(field => field.Id);

                foreach (var sourceBlock in definition.Blocks)
                {
                    if (!sourceBlocks.ContainsKey(sourceBlock.SourceId))
                        throw new InvalidOperationException("Un bloc source n’appartient pas au template privé indiqué.");
                    foreach (var field in sourceBlock.Fields)
                    {
                        if (!sourceFields.TryGetValue(field.SourceId, out var sourceField) ||
                            sourceField.BlockDefinitionId != sourceBlock.SourceId)
                            throw new InvalidOperationException("Un champ source n’appartient pas au bloc indiqué.");
                        var canonicalId = field.SourceIdentityId ?? sourceField.SourceFieldDefinitionId ?? sourceField.Id;
                        if (sourceField.SourceFieldDefinitionId is Guid existingIdentity && existingIdentity != canonicalId)
                            throw new InvalidOperationException("L’identité source du champ est incohérente.");
                        if (sourceField.SourceFieldDefinitionId is null)
                        {
                            sourceField.SourceFieldDefinitionId = canonicalId;
                            connection.Update(sourceField);
                        }
                        sourceFieldIdentities[field.SourceId] = canonicalId;
                    }
                }

                foreach (var field in definition.StandaloneFields ?? [])
                {
                    if (!sourceFields.TryGetValue(field.SourceId, out var sourceField) ||
                        sourceField.BlockDefinitionId is not null)
                        throw new InvalidOperationException("Un champ autonome source n’appartient pas au template privé indiqué.");
                    var canonicalId = field.SourceIdentityId ?? sourceField.SourceFieldDefinitionId ?? sourceField.Id;
                    if (sourceField.SourceFieldDefinitionId is Guid existingIdentity && existingIdentity != canonicalId)
                        throw new InvalidOperationException("L’identité source du champ autonome est incohérente.");
                    if (sourceField.SourceFieldDefinitionId is null)
                    {
                        sourceField.SourceFieldDefinitionId = canonicalId;
                        connection.Update(sourceField);
                    }
                    sourceFieldIdentities[field.SourceId] = canonicalId;
                }
            }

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
                        SourceFieldDefinitionId = field.SourceIdentityId ?? sourceFieldIdentities.GetValueOrDefault(field.SourceId, field.SourceId),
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
                    SourceFieldDefinitionId = field.SourceIdentityId ?? sourceFieldIdentities.GetValueOrDefault(field.SourceId, field.SourceId),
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
                    }).Where(item => item.BlockId is not null || item.FieldId is not null ||
                        string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase)).ToArray())).ToArray();
            templateRow.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(pages));
            connection.Update(templateRow);
        }, cancellationToken);
        return templateId;
    }
}