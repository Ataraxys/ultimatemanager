using System.Text.Json;
using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// SQLite implementation of dynamic-form structure mutations.
/// Workspace checks, protected-template rules and dependent-row cleanup live here.
/// </summary>
public sealed class SqliteDynamicFormStructureRepository : IDynamicFormStructureRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteDynamicFormStructureRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<DynamicFormStructureBlock> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var template = await _database.ReadAsync(connection => connection.FindAsync<EntityTemplateRow>(templateId), cancellationToken);
        EnsureEditableTemplate(template, workspaceId);

        var block = new BlockDefinitionRow
        {
            Id = Guid.NewGuid(),
            TemplateId = templateId,
            Name = name?.Trim() ?? string.Empty
        };

        await _database.ExecuteTransactionAsync(transaction =>
        {
            EnsureEditableTemplate(transaction.Find<EntityTemplateRow>(templateId), workspaceId);
            block.DisplayOrder = transaction.Table<BlockDefinitionRow>().Where(item => item.TemplateId == templateId).Count();
            transaction.Insert(block);
            SynchronizeBlockPageLayout(transaction, templateId);
            TouchTemplate(transaction, templateId, workspaceId);
        }, cancellationToken);

        return new DynamicFormStructureBlock(block.Id, block.TemplateId, block.Name, block.DisplayOrder);
    }

    public async Task<DynamicFormStructureField> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var block = await _database.ReadAsync(connection => connection.FindAsync<BlockDefinitionRow>(blockId), cancellationToken);
        var template = block is null ? null : await _database.ReadAsync(
            connection => connection.FindAsync<EntityTemplateRow>(block.TemplateId), cancellationToken);
        EnsureEditableTemplate(template, workspaceId);
        if (block is null)
            throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");

        var field = new FieldDefinitionRow
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = block.Id,
            TemplateId = block.TemplateId,
            Label = label?.Trim() ?? string.Empty,
            FieldType = (int)fieldType,
            OptionsJson = "[]"
        };

        await _database.ExecuteTransactionAsync(transaction =>
        {
            var currentBlock = transaction.Find<BlockDefinitionRow>(blockId);
            var currentTemplate = currentBlock is null ? null : transaction.Find<EntityTemplateRow>(currentBlock.TemplateId);
            EnsureEditableTemplate(currentTemplate, workspaceId);
            if (currentBlock is null)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            field.DisplayOrder = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == blockId).Count();
            transaction.Insert(field);
            TouchTemplate(transaction, currentTemplate!.Id, workspaceId);
        }, cancellationToken);

        return ToApplicationField(field);
    }

    public async Task<DynamicFormStructureField> AddStandaloneFieldAsync(
        Guid templateId, Guid pageId, string label, FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        // Field labels are intentionally optional: users can add a field first
        // and name it later from the structure editor.
        var fieldName = label?.Trim() ?? string.Empty;
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicFormStructureField? created = null;

        await _database.ExecuteTransactionAsync(transaction =>
        {
            var template = transaction.Find<EntityTemplateRow>(templateId);
            EnsureEditableTemplate(template, workspaceId);
            var layout = JsonSerializer.Deserialize<DynamicFormTemplatePageLayout>(template!.PageLayoutJson)
                ?? throw new InvalidDataException("La composition des pages du modèle est invalide.");
            var pages = layout.Pages.OrderBy(page => page.DisplayOrder).ToList();
            var pageIndex = pages.FindIndex(page => page.Id == pageId);
            if (pageIndex < 0)
                throw new InvalidOperationException("La page sélectionnée n’appartient pas à ce modèle.");

            var page = pages[pageIndex];
            var field = new FieldDefinitionRow
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = null,
                TemplateId = templateId,
                Label = fieldName,
                FieldType = (int)fieldType,
                DisplayOrder = transaction.Table<FieldDefinitionRow>()
                    .Where(item => item.TemplateId == templateId && item.BlockDefinitionId == null).Count(),
                OptionsJson = "[]"
            };
            transaction.Insert(field);

            var item = new DynamicFormTemplatePageItem("Field", null, field.Id, page.Items.Count);
            pages[pageIndex] = page with { Items = page.Items.Append(item).ToArray() };
            template.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(
                pages.Select((current, index) => current with { DisplayOrder = index }).ToArray()));
            template.UpdatedAt = DateTime.UtcNow;
            transaction.Update(template);
            created = ToApplicationField(field);
        }, cancellationToken);

        return created ?? throw new InvalidOperationException("Le champ autonome n’a pas pu être créé.");
    }

    public async Task UpdatePageLayoutAsync(
        Guid templateId,
        IReadOnlyList<DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 0)
            throw new InvalidOperationException("Un modèle doit conserver au moins une page.");
        if (pages.Any(page => page.Id == Guid.Empty || string.IsNullOrWhiteSpace(page.Title)) ||
            pages.Select(page => page.Id).Distinct().Count() != pages.Count)
            throw new InvalidOperationException("Les pages doivent avoir des identifiants uniques et un titre.");

        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var template = transaction.Find<EntityTemplateRow>(templateId);
            EnsureEditableTemplate(template, workspaceId);

            var blockIds = transaction.Table<BlockDefinitionRow>()
                .Where(block => block.TemplateId == templateId)
                .Select(block => block.Id)
                .ToHashSet();
            var fieldIds = transaction.Table<FieldDefinitionRow>()
                .Where(field => field.TemplateId == templateId && field.BlockDefinitionId == null)
                .Select(field => field.Id)
                .ToHashSet();
            var assignedBlocks = new HashSet<Guid>();
            var assignedFields = new HashSet<Guid>();
            var assignedListKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var normalizedPages = new List<DynamicFormTemplatePage>(pages.Count);

            foreach (var page in pages.OrderBy(item => item.DisplayOrder))
            {
                var normalizedItems = new List<DynamicFormTemplatePageItem>();
                foreach (var item in page.Items.OrderBy(item => item.DisplayOrder))
                {
                    if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                        item.BlockId is Guid blockId && item.FieldId is null &&
                        blockIds.Contains(blockId) && assignedBlocks.Add(blockId))
                    {
                        normalizedItems.Add(item with { Type = "Block", DisplayOrder = normalizedItems.Count });
                    }
                    else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                             item.FieldId is Guid fieldId && item.BlockId is null &&
                             fieldIds.Contains(fieldId) && assignedFields.Add(fieldId))
                    {
                        normalizedItems.Add(item with { Type = "Field", DisplayOrder = normalizedItems.Count });
                    }
                    else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                             item.BlockId is null && item.FieldId is null &&
                             !string.IsNullOrWhiteSpace(item.ObjectKey) && assignedListKeys.Add(item.ObjectKey))
                    {
                        normalizedItems.Add(item with { Type = "List", DisplayOrder = normalizedItems.Count });
                    }
                    else
                    {
                        throw new InvalidOperationException("La composition contient une référence invalide ou dupliquée.");
                    }
                }

                normalizedPages.Add(page with
                {
                    Title = page.Title.Trim(),
                    DisplayOrder = normalizedPages.Count,
                    Items = normalizedItems
                });
            }

            if (assignedBlocks.Count != blockIds.Count || assignedFields.Count != fieldIds.Count)
                throw new InvalidOperationException("Chaque bloc et chaque champ doit être placé sur une page.");

            template!.PageLayoutJson = JsonSerializer.Serialize(
                new DynamicFormTemplatePageLayout(normalizedPages));
            template.UpdatedAt = DateTime.UtcNow;
            transaction.Update(template);
        }, cancellationToken);
    }


    /// <summary>
    /// Replaces a complete template structure atomically. Existing field values are retained
    /// by stable field ID; removed fields with stored values and removed blocks with instances
    /// are rejected so a structural edit can never silently discard contact data.
    /// </summary>
    public async Task ReplaceStructureAsync(
        Guid templateId,
        IReadOnlyList<DynamicFormTemplateBlock> blocks,
        IReadOnlyList<DynamicFormTemplateField> standaloneFields,
        IReadOnlyList<DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(standaloneFields);
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 0)
            throw new InvalidOperationException("Un modèle doit conserver au moins une page.");

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;

        var allFields = blocks.SelectMany(block => block.Fields).Concat(standaloneFields).ToArray();
        var blockIds = blocks.Select(block => block.Id).ToHashSet();
        var fieldIds = allFields.Select(field => field.Id).ToArray();
        if (blocks.Any(block => block.Id == Guid.Empty || string.IsNullOrWhiteSpace(block.Name)) ||
            blockIds.Count != blocks.Count ||
            allFields.Any(field => field.Id == Guid.Empty) ||
            fieldIds.Distinct().Count() != fieldIds.Length)
            throw new InvalidOperationException("La structure contient des identifiants dupliqués ou des éléments invalides.");

        if (pages.Any(page => page.Id == Guid.Empty || string.IsNullOrWhiteSpace(page.Title)) ||
            pages.Select(page => page.Id).Distinct().Count() != pages.Count)
            throw new InvalidOperationException("Les pages doivent avoir des identifiants uniques et un titre.");

        await _database.ExecuteTransactionAsync(transaction =>
        {
            var template = transaction.Find<EntityTemplateRow>(templateId);
            EnsureEditableTemplate(template, workspaceId);

            var existingBlocks = transaction.Table<BlockDefinitionRow>()
                .Where(item => item.TemplateId == templateId).ToList();
            var existingFields = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.TemplateId == templateId).ToList();
            var existingBlockIds = existingBlocks.Select(item => item.Id).ToHashSet();
            var existingFieldIds = existingFields.Select(item => item.Id).ToHashSet();

            if (blocks.Any(block => existingBlockIds.Contains(block.Id) == false && block.Id != Guid.Empty) ||
                allFields.Any(field => existingFieldIds.Contains(field.Id) == false && field.Id != Guid.Empty))
            {
                // New draft elements may use fresh IDs, but an ID already owned by another
                // template must never be reassigned to this one.
                var foreignBlockIds = blocks.Where(block => !existingBlockIds.Contains(block.Id))
                    .Select(block => block.Id).ToArray();
                var foreignFieldIds = allFields.Where(field => !existingFieldIds.Contains(field.Id))
                    .Select(field => field.Id).ToArray();
                if (foreignBlockIds.Any(id => transaction.Find<BlockDefinitionRow>(id) is not null) ||
                    foreignFieldIds.Any(id => transaction.Find<FieldDefinitionRow>(id) is not null))
                    throw new InvalidOperationException("Un élément de la structure appartient déjà à un autre modèle.");
            }

            var retainedBlockIds = blockIds;
            var retainedFieldIds = fieldIds.ToHashSet();
            var removedBlockIds = existingBlockIds.Except(retainedBlockIds).ToArray();
            var removedFieldIds = existingFieldIds.Except(retainedFieldIds).ToArray();

            foreach (var removedFieldId in removedFieldIds)
            {
                EnsureNoExternalRecordReferencesToField(transaction, removedFieldId, templateId, workspaceId);
                var valueCount = transaction.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM FieldValues fv INNER JOIN EntityRecords er ON er.Id = fv.EntityRecordId " +
                    "WHERE fv.FieldDefinitionId = ? AND er.TemplateId = ? AND er.WorkspaceId = ?",
                    removedFieldId, templateId, workspaceId);
                if (valueCount > 0)
                    throw new InvalidOperationException(
                        "Validation refusée : un champ supprimé contient des données. Déplacez ou videz explicitement ces données avant de retirer ce champ.");
            }

            foreach (var removedBlockId in removedBlockIds)
            {
                EnsureNoExternalRecordReferencesToBlock(transaction, removedBlockId, templateId, workspaceId);
                var instanceCount = transaction.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM BlockInstances bi INNER JOIN EntityRecords er ON er.Id = bi.EntityRecordId " +
                    "WHERE bi.BlockDefinitionId = ? AND er.TemplateId = ? AND er.WorkspaceId = ?",
                    removedBlockId, templateId, workspaceId);
                if (instanceCount > 0)
                    throw new InvalidOperationException(
                        "Validation refusée : un bloc supprimé possède une instance dans la fiche. Les instances doivent être conservées ou traitées explicitement.");
            }

            foreach (var block in blocks.OrderBy(item => item.DisplayOrder))
            {
                var row = existingBlocks.FirstOrDefault(item => item.Id == block.Id)
                    ?? new BlockDefinitionRow { Id = block.Id, TemplateId = templateId };
                row.Name = block.Name.Trim();
                row.DisplayOrder = block.DisplayOrder;
                if (existingBlocks.Any(item => item.Id == block.Id))
                    transaction.Update(row);
                else
                    transaction.Insert(row);
            }

            foreach (var fieldEntry in blocks.SelectMany(block => block.Fields.Select(field => (BlockId: (Guid?)block.Id, Field: field)))
                         .Concat(standaloneFields.Select(field => (BlockId: (Guid?)null, Field: field))))
            {
                var field = fieldEntry.Field;
                if (fieldEntry.BlockId is Guid parentId && !retainedBlockIds.Contains(parentId))
                    throw new InvalidOperationException("Un champ référence un bloc absent de la structure.");

                var row = existingFields.FirstOrDefault(item => item.Id == field.Id)
                    ?? new FieldDefinitionRow { Id = field.Id, TemplateId = templateId };
                var oldType = (FieldType)row.FieldType;
                if (existingFieldIds.Contains(field.Id) && oldType != field.FieldType)
                {
                    var values = transaction.Query<FieldValueRow>(
                        "SELECT * FROM FieldValues WHERE FieldDefinitionId = ? " +
                        "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ? AND WorkspaceId = ?)",
                        field.Id, templateId, workspaceId);
                    foreach (var value in values)
                    {
                        value.ValueJson = DynamicFormFieldValueConverter.Convert(oldType, field.FieldType, value.ValueJson);
                        value.UpdatedAt = DateTime.UtcNow;
                        transaction.Update(value);
                    }
                }

                row.TemplateId = templateId;
                row.BlockDefinitionId = fieldEntry.BlockId;
                row.Label = field.Label.Trim();
                row.FieldType = (int)field.FieldType;
                row.DisplayOrder = field.DisplayOrder;
                row.OptionsJson = field.OptionsJson ?? "[]";
                if (existingFieldIds.Contains(field.Id))
                    transaction.Update(row);
                else
                    transaction.Insert(row);
            }

            foreach (var fieldId in removedFieldIds)
                transaction.Delete(existingFields.First(item => item.Id == fieldId));
            foreach (var blockId in removedBlockIds)
                transaction.Delete(existingBlocks.First(item => item.Id == blockId));

            // A block added to a template must also exist on records that were created
            // before that block. This is especially important when a flat list-item
            // template is upgraded to the reusable block-based Agenda record sheet.
            var existingRecords = transaction.Table<EntityRecordRow>()
                .Where(record => record.TemplateId == templateId && record.WorkspaceId == workspaceId)
                .ToList();
            foreach (var record in existingRecords)
            {
                foreach (var block in blocks)
                {
                    var hasInstance = transaction.Table<BlockInstanceRow>()
                        .Any(instance => instance.EntityRecordId == record.Id &&
                                         instance.BlockDefinitionId == block.Id);
                    if (hasInstance)
                        continue;
                    transaction.Insert(new BlockInstanceRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = block.Id,
                        Name = block.Name.Trim(),
                        DisplayOrder = block.DisplayOrder
                    });
                }
            }

            var normalizedPages = new List<DynamicFormTemplatePage>(pages.Count);
            var assignedBlocks = new HashSet<Guid>();
            var assignedStandaloneFields = new HashSet<Guid>();
            var assignedListKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var page in pages.OrderBy(item => item.DisplayOrder))
            {
                var items = new List<DynamicFormTemplatePageItem>();
                foreach (var item in page.Items.OrderBy(item => item.DisplayOrder))
                {
                    if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                        item.BlockId is Guid blockId && item.FieldId is null &&
                        retainedBlockIds.Contains(blockId) && assignedBlocks.Add(blockId))
                        items.Add(item with { Type = "Block", DisplayOrder = items.Count });
                    else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                             item.FieldId is Guid fieldId && item.BlockId is null &&
                             standaloneFields.Any(field => field.Id == fieldId) &&
                             assignedStandaloneFields.Add(fieldId))
                        items.Add(item with { Type = "Field", DisplayOrder = items.Count });
                    else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                             item.BlockId is null && item.FieldId is null &&
                             !string.IsNullOrWhiteSpace(item.ObjectKey) && assignedListKeys.Add(item.ObjectKey))
                        items.Add(item with { Type = "List", DisplayOrder = items.Count });
                    else
                        throw new InvalidOperationException("La composition des pages contient une référence invalide ou dupliquée.");
                }
                normalizedPages.Add(page with
                {
                    Title = page.Title.Trim(),
                    DisplayOrder = normalizedPages.Count,
                    Items = items
                });
            }

            if (assignedBlocks.Count != retainedBlockIds.Count ||
                assignedStandaloneFields.Count != standaloneFields.Count)
                throw new InvalidOperationException("Chaque bloc et chaque champ autonome doit être placé exactement une fois.");

            template!.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(normalizedPages));
            template.UpdatedAt = DateTime.UtcNow;
            transaction.Update(template);
        }, cancellationToken);
    }

    public async Task UpdateBlockAsync(Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var block = GetEditableBlock(transaction, blockId, workspaceId);
            block.Name = name?.Trim() ?? string.Empty;
            block.DisplayOrder = displayOrder;
            transaction.Update(block);
            TouchTemplate(transaction, block.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task UpdateFieldAsync(Guid fieldId, string label, FieldType fieldType, int displayOrder, string optionsJson, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var field = transaction.Find<FieldDefinitionRow>(fieldId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            var template = transaction.Find<EntityTemplateRow>(field.TemplateId);
            EnsureEditableTemplate(template, workspaceId);
            var block = field.BlockDefinitionId is Guid blockId
                ? GetEditableBlock(transaction, blockId, workspaceId)
                : null;
            if (block is not null && block.TemplateId != field.TemplateId)
                throw new InvalidOperationException("Le champ n’appartient pas au modèle attendu.");
            var oldType = (FieldType)field.FieldType;
            if (oldType != fieldType)
            {
                // A malformed legacy reference must not let one Workspace rewrite another Workspace's values.
                var values = transaction.Query<FieldValueRow>(
                    "SELECT * FROM FieldValues WHERE FieldDefinitionId = ? " +
                    "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ? AND WorkspaceId = ?)",
                    field.Id, field.TemplateId, workspaceId);
                foreach (var value in values)
                {
                    value.ValueJson = DynamicFormFieldValueConverter.Convert(oldType, fieldType, value.ValueJson);
                    value.UpdatedAt = DateTime.UtcNow;
                    transaction.Update(value);
                }
            }

            field.Label = label?.Trim() ?? string.Empty;
            field.FieldType = (int)fieldType;
            field.DisplayOrder = displayOrder;
            field.OptionsJson = optionsJson ?? "[]";
            transaction.Update(field);
            TouchTemplate(transaction, field.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var block = GetEditableBlock(transaction, blockId, workspaceId);
            EnsureTemplateHasAtMostOneRecord(transaction, block.TemplateId, workspaceId);
            EnsureNoExternalRecordReferencesToBlock(transaction, block.Id, block.TemplateId, workspaceId);
            transaction.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN " +
                "(SELECT Id FROM EntityRecords WHERE TemplateId = ? AND WorkspaceId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                block.TemplateId, workspaceId, block.Id);
            transaction.Execute(
                "DELETE FROM BlockInstances WHERE BlockDefinitionId = ? " +
                "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ? AND WorkspaceId = ?)",
                block.Id, block.TemplateId, workspaceId);
            transaction.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            transaction.Delete(block);
            NormalizeBlockOrder(transaction, block.TemplateId);
            SynchronizeBlockPageLayout(transaction, block.TemplateId);
            TouchTemplate(transaction, block.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var field = transaction.Find<FieldDefinitionRow>(fieldId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            var template = transaction.Find<EntityTemplateRow>(field.TemplateId);
            EnsureEditableTemplate(template, workspaceId);
            EnsureTemplateHasAtMostOneRecord(transaction, field.TemplateId, workspaceId);
            EnsureNoExternalRecordReferencesToField(transaction, field.Id, field.TemplateId, workspaceId);
            transaction.Execute(
                "DELETE FROM FieldValues WHERE FieldDefinitionId = ? " +
                "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ? AND WorkspaceId = ?)",
                field.Id, field.TemplateId, workspaceId);
            transaction.Delete(field);
            if (field.BlockDefinitionId is Guid blockId)
                NormalizeFieldOrder(transaction, blockId);
            RemoveFieldFromPageLayout(transaction, field.TemplateId, field.Id);
            TouchTemplate(transaction, field.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            EnsureEditableTemplate(transaction.Find<EntityTemplateRow>(templateId), workspaceId);
            var blocks = transaction.Table<BlockDefinitionRow>().Where(item => item.TemplateId == templateId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(blocks, item => item.Id == blockId, offset);
            for (var index = 0; index < blocks.Count; index++)
            {
                blocks[index].DisplayOrder = index;
                transaction.Update(blocks[index]);
            }
            SynchronizeBlockPageLayout(transaction, templateId);
            TouchTemplate(transaction, templateId, workspaceId);
        }, cancellationToken);
    }

    public async Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var block = GetEditableBlock(transaction, blockId, workspaceId);
            var fields = transaction.Table<FieldDefinitionRow>().Where(item => item.BlockDefinitionId == blockId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(fields, item => item.Id == fieldId, offset);
            for (var index = 0; index < fields.Count; index++)
            {
                fields[index].DisplayOrder = index;
                transaction.Update(fields[index]);
            }
            TouchTemplate(transaction, block.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var block = GetEditableBlock(transaction, blockId, workspaceId);
            var fields = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == blockId)
                .OrderBy(item => item.DisplayOrder)
                .ToList();
            var sourceIndex = fields.FindIndex(item => item.Id == fieldId);
            if (sourceIndex < 0 || fields.Count <= 1)
                return;

            var destinationIndex = Math.Clamp(targetIndex, 0, fields.Count - 1);
            if (sourceIndex == destinationIndex)
                return;

            var moving = fields[sourceIndex];
            fields.RemoveAt(sourceIndex);
            fields.Insert(destinationIndex, moving);
            for (var index = 0; index < fields.Count; index++)
            {
                if (fields[index].DisplayOrder == index)
                    continue;
                fields[index].DisplayOrder = index;
                transaction.Update(fields[index]);
            }

            TouchTemplate(transaction, block.TemplateId, workspaceId);
        }, cancellationToken);
    }

    public async Task MoveFieldToBlockAsync(
        Guid sourceBlockId,
        Guid targetBlockId,
        Guid fieldId,
        int targetIndex,
        CancellationToken cancellationToken = default)
    {
        if (sourceBlockId == targetBlockId)
            throw new ArgumentException("Le bloc source et le bloc cible doivent être différents.");

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(transaction =>
        {
            var sourceBlock = GetEditableBlock(transaction, sourceBlockId, workspaceId);
            var targetBlock = GetEditableBlock(transaction, targetBlockId, workspaceId);
            if (sourceBlock.TemplateId != targetBlock.TemplateId)
                throw new InvalidOperationException("Un champ ne peut être déplacé que vers un bloc du même modèle.");

            var field = transaction.Table<FieldDefinitionRow>()
                .FirstOrDefault(item => item.Id == fieldId && item.BlockDefinitionId == sourceBlockId)
                ?? throw new InvalidOperationException("Le champ n’existe plus dans le bloc source.");

            var sourceFields = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == sourceBlockId && item.Id != fieldId)
                .OrderBy(item => item.DisplayOrder)
                .ToList();
            var targetFields = transaction.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == targetBlockId)
                .OrderBy(item => item.DisplayOrder)
                .ToList();

            field.BlockDefinitionId = targetBlockId;
            targetFields.Insert(Math.Clamp(targetIndex, 0, targetFields.Count), field);
            for (var index = 0; index < sourceFields.Count; index++)
            {
                sourceFields[index].DisplayOrder = index;
                transaction.Update(sourceFields[index]);
            }
            for (var index = 0; index < targetFields.Count; index++)
            {
                targetFields[index].DisplayOrder = index;
                transaction.Update(targetFields[index]);
            }

            TouchTemplate(transaction, sourceBlock.TemplateId, workspaceId);
        }, cancellationToken);
    }

    private static DynamicFormStructureField ToApplicationField(FieldDefinitionRow field) =>
        new(field.Id, field.TemplateId, field.BlockDefinitionId, field.Label, (FieldType)field.FieldType, field.DisplayOrder, field.OptionsJson);

    private static void EnsureEditableTemplate(EntityTemplateRow? template, Guid workspaceId)
    {
        if (template is null || template.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        var isAppointmentRecordTemplate =
            string.Equals(template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase);
        if (template.IsSystem && !isAppointmentRecordTemplate)
            throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
    }

    private static BlockDefinitionRow GetEditableBlock(SQLiteConnection transaction, Guid blockId, Guid workspaceId)
    {
        var block = transaction.Find<BlockDefinitionRow>(blockId)
            ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
        EnsureEditableTemplate(transaction.Find<EntityTemplateRow>(block.TemplateId), workspaceId);
        return block;
    }

    private static void EnsureTemplateHasAtMostOneRecord(SQLiteConnection transaction, Guid templateId, Guid workspaceId)
    {
        var records = transaction.Table<EntityRecordRow>().Where(record => record.TemplateId == templateId).ToList();
        if (records.Count > 1 || records.Any(record => record.WorkspaceId != workspaceId))
            throw new InvalidOperationException(
                "La structure est utilisée par plusieurs fiches. Clonez le template avant de supprimer des blocs ou champs.");
    }

    private static void EnsureNoExternalRecordReferencesToBlock(
        SQLiteConnection transaction,
        Guid blockId,
        Guid templateId,
        Guid workspaceId)
    {
        var externalInstances = transaction.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM BlockInstances bi " +
            "INNER JOIN EntityRecords er ON er.Id = bi.EntityRecordId " +
            "WHERE bi.BlockDefinitionId = ? AND (er.WorkspaceId <> ? OR er.TemplateId <> ?)",
            blockId, workspaceId, templateId);
        var externalValues = transaction.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldValues fv " +
            "INNER JOIN EntityRecords er ON er.Id = fv.EntityRecordId " +
            "INNER JOIN FieldDefinitions fd ON fd.Id = fv.FieldDefinitionId " +
            "WHERE fd.BlockDefinitionId = ? AND (er.WorkspaceId <> ? OR er.TemplateId <> ?)",
            blockId, workspaceId, templateId);
        if (externalInstances > 0 || externalValues > 0)
            throw new InvalidOperationException(
                "Le bloc est référencé par une fiche extérieure à son modèle. La suppression est refusée.");
    }

    private static void EnsureNoExternalRecordReferencesToField(
        SQLiteConnection transaction,
        Guid fieldId,
        Guid templateId,
        Guid workspaceId)
    {
        var externalValues = transaction.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldValues fv " +
            "INNER JOIN EntityRecords er ON er.Id = fv.EntityRecordId " +
            "WHERE fv.FieldDefinitionId = ? AND (er.WorkspaceId <> ? OR er.TemplateId <> ?)",
            fieldId, workspaceId, templateId);
        if (externalValues > 0)
            throw new InvalidOperationException(
                "Le champ est référencé par une fiche extérieure à son modèle. La suppression est refusée.");
    }

    private static void NormalizeBlockOrder(SQLiteConnection transaction, Guid templateId)
    {
        var blocks = transaction.Table<BlockDefinitionRow>().Where(item => item.TemplateId == templateId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < blocks.Count; index++)
        {
            blocks[index].DisplayOrder = index;
            transaction.Update(blocks[index]);
        }
    }

    private static void NormalizeFieldOrder(SQLiteConnection transaction, Guid blockId)
    {
        var fields = transaction.Table<FieldDefinitionRow>().Where(item => item.BlockDefinitionId == blockId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < fields.Count; index++)
        {
            fields[index].DisplayOrder = index;
            transaction.Update(fields[index]);
        }
    }

    private static void MoveItem<T>(IList<T> items, Func<T, bool> predicate, int offset)
    {
        var currentIndex = -1;
        for (var index = 0; index < items.Count; index++)
            if (predicate(items[index])) { currentIndex = index; break; }
        if (currentIndex < 0)
            throw new InvalidOperationException("L’élément demandé n’existe pas.");

        var targetIndex = Math.Clamp(currentIndex + offset, 0, items.Count - 1);
        if (currentIndex == targetIndex)
            return;
        var item = items[currentIndex];
        items.RemoveAt(currentIndex);
        items.Insert(targetIndex, item);
    }

    /// <summary>
    /// Keeps the persisted page composition aligned with block lifecycle operations.
    /// Existing page assignments are preserved; newly-created legacy blocks are placed
    /// on the first page, and deleted blocks are removed from the layout.
    /// </summary>
    private static void SynchronizeBlockPageLayout(SQLiteConnection transaction, Guid templateId)
    {
        var template = transaction.Find<EntityTemplateRow>(templateId);
        if (template is null)
            return;

        DynamicFormTemplatePageLayout? layout;
        try
        {
            layout = JsonSerializer.Deserialize<DynamicFormTemplatePageLayout>(template.PageLayoutJson);
        }
        catch (JsonException)
        {
            throw new InvalidDataException("La composition des pages du modèle est invalide.");
        }

        var pages = (layout?.Pages ?? []).OrderBy(page => page.DisplayOrder).ToList();
        if (pages.Count == 0)
            pages.Add(new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, []));

        var blocks = transaction.Table<BlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId)
            .ToDictionary(block => block.Id);
        var assigned = new HashSet<Guid>();
        var updatedPages = new List<DynamicFormTemplatePage>(pages.Count);

        foreach (var page in pages)
        {
            var items = page.Items
                .Where(item => !string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase)
                    || item.BlockId is Guid id && blocks.ContainsKey(id))
                .Select(item =>
                {
                    if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase)
                        && item.BlockId is Guid blockId)
                        assigned.Add(blockId);
                    return item;
                })
                .ToList();

            var pageBlockItems = items
                .Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase)
                    && item.BlockId is not null)
                .OrderBy(item => blocks[item.BlockId!.Value].DisplayOrder)
                .ToList();
            var otherItems = items
                .Where(item => !string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase))
                .OrderBy(item => item.DisplayOrder)
                .ToList();
            var normalizedItems = pageBlockItems.Concat(otherItems)
                .Select((item, index) => item with { DisplayOrder = index })
                .ToArray();
            updatedPages.Add(page with { Items = normalizedItems });
        }

        var firstPage = updatedPages[0];
        var additions = blocks.Values
            .Where(block => !assigned.Contains(block.Id))
            .OrderBy(block => block.DisplayOrder)
            .Select((block, index) => new DynamicFormTemplatePageItem("Block", block.Id, null,
                firstPage.Items.Count + index))
            .ToArray();
        if (additions.Length > 0)
            updatedPages[0] = firstPage with { Items = firstPage.Items.Concat(additions).ToArray() };

        template.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(
            updatedPages.Select((page, index) => page with { DisplayOrder = index }).ToArray()));
        template.UpdatedAt = DateTime.UtcNow;
        transaction.Update(template);
    }

    private static void RemoveFieldFromPageLayout(SQLiteConnection transaction, Guid templateId, Guid fieldId)
    {
        var template = transaction.Find<EntityTemplateRow>(templateId);
        if (template is null)
            return;
        var layout = JsonSerializer.Deserialize<DynamicFormTemplatePageLayout>(template.PageLayoutJson);
        if (layout is null)
            return;
        template.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(
            layout.Pages.Select(page => page with
            {
                Items = page.Items.Where(item => item.FieldId != fieldId).ToArray()
            }).ToArray()));
        transaction.Update(template);
    }

    private static void TouchTemplate(SQLiteConnection transaction, Guid templateId, Guid workspaceId)
    {
        var template = transaction.Find<EntityTemplateRow>(templateId);
        if (template is null || template.WorkspaceId != workspaceId)
            return;
        template.UpdatedAt = DateTime.UtcNow;
        transaction.Update(template);
    }
}
