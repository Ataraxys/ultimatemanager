using SQLite;
using System.Globalization;
using System.Text.Json;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Domain.Clients;
using UltimateManager.Infrastructure.Persistence.Mappers;
using UltimateManager.Domain.DynamicForms;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms;

/// <summary>
/// Transactional SQLite writer for dynamic field values. Workspace and template
/// ownership are revalidated inside the write transaction to prevent cross-workspace
/// writes and stale UI state from bypassing the boundary.
/// </summary>
public sealed class SqliteDynamicFormCommands : IDynamicFormCommands
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteDynamicFormSchemaInitializer _schemaInitializer;

    public SqliteDynamicFormCommands(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        SqliteDynamicFormSchemaInitializer schemaInitializer)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _schemaInitializer = schemaInitializer;
    }

    public async Task<DynamicTemplateDto> CreateTemplateAsync(
        string name,
        string entityType = "Client",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est obligatoire.", nameof(name));
        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Le type d'objet est obligatoire.", nameof(entityType));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var now = DateTime.UtcNow;
        var template = new DynamicTemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            OwnerClientId = null,
            IsReusable = true,
            IsSystem = false,
            Name = name.Trim(),
            EntityType = entityType.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        await _database.ExecuteTransactionAsync(connection =>
        {
            // Revalidate the active Workspace inside the transaction boundary.
            if (_workspaceContext.WorkspaceId != workspaceId)
                throw new InvalidOperationException("L'espace de travail actif a changé.");
            connection.Insert(template);
        }, cancellationToken);

        return new DynamicTemplateDto(
            template.Id,
            template.WorkspaceId,
            template.Name,
            template.EntityType,
            template.OwnerClientId,
            template.IsSystem,
            template.IsReusable,
            Array.Empty<DynamicBlockDto>());
    }

    public async Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");
            if (connection.Table<DynamicRecordRow>().Any(record => record.TemplateId == templateId))
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche et ne peut pas être supprimé.");

            var blocks = connection.Table<DynamicBlockRow>()
                .Where(block => block.TemplateId == templateId).ToList();
            foreach (var block in blocks)
            {
                var fields = connection.Table<DynamicFieldRow>()
                    .Where(field => field.BlockDefinitionId == block.Id).ToList();
                foreach (var field in fields)
                    connection.Delete(field);
                connection.Delete(block);
            }
            connection.Delete(template);
        }, cancellationToken);
    }

    public async Task<DynamicTemplateDto> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        bool requireClientOwnedSource = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est obligatoire.", nameof(name));
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicTemplateRow? clone = null;
        var cloneBlocks = new List<DynamicBlockRow>();
        var cloneFields = new List<DynamicFieldRow>();

        await _database.ExecuteTransactionAsync(connection =>
        {
            var source = connection.Find<DynamicTemplateRow>(sourceTemplateId);
            if (source is null || source.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle source n’existe pas dans cet espace de travail.");
            if (requireClientOwnedSource && source.OwnerClientId is null)
                throw new InvalidOperationException("Seule la structure privée d’un contact peut être sauvegardée comme modèle.");

            var now = DateTime.UtcNow;
            clone = new DynamicTemplateRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                OwnerClientId = null,
                IsReusable = true,
                IsSystem = false,
                Name = name.Trim(),
                EntityType = source.EntityType,
                CreatedAt = now,
                UpdatedAt = now
            };
            connection.Insert(clone);

            var sourceBlocks = connection.Table<DynamicBlockRow>()
                .Where(item => item.TemplateId == source.Id)
                .OrderBy(item => item.DisplayOrder).ToList();
            foreach (var sourceBlock in sourceBlocks)
            {
                var block = new DynamicBlockRow
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Name,
                    DisplayOrder = sourceBlock.DisplayOrder
                };
                connection.Insert(block);
                cloneBlocks.Add(block);

                var sourceFields = connection.Table<DynamicFieldRow>()
                    .Where(item => item.BlockDefinitionId == sourceBlock.Id)
                    .OrderBy(item => item.DisplayOrder).ToList();
                foreach (var sourceField in sourceFields)
                {
                    var field = new DynamicFieldRow
                    {
                        Id = Guid.NewGuid(),
                        LogicalId = sourceField.LogicalId,
                        BlockDefinitionId = block.Id,
                        Label = sourceField.Label,
                        FieldType = sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson
                    };
                    connection.Insert(field);
                    cloneFields.Add(field);
                }
            }
        }, cancellationToken);

        return new DynamicTemplateDto(
            clone!.Id, clone.WorkspaceId, clone.Name, clone.EntityType, clone.OwnerClientId, clone.IsSystem, clone.IsReusable,
            cloneBlocks.Select(block => new DynamicBlockDto(
                block.Id, block.Name, block.DisplayOrder,
                cloneFields.Where(field => field.BlockDefinitionId == block.Id)
                    .OrderBy(field => field.DisplayOrder)
                    .Select(field => new DynamicFieldDto(
                        field.Id, field.LogicalId, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson))
                    .ToArray())).ToArray());
    }

    public async Task<DynamicBlockTemplateDto> SaveBlockTemplateAsync(
        string name,
        string blockName,
        IReadOnlyList<DynamicBlockTemplateFieldInput> fields,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle de bloc est obligatoire.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName))
            throw new ArgumentException("Le nom du bloc est obligatoire.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Any(field => string.IsNullOrWhiteSpace(field.Label)))
            throw new ArgumentException("Chaque champ doit avoir un libellé.", nameof(fields));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var template = new DynamicBlockTemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            BlockName = blockName.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var createdFields = new List<DynamicBlockTemplateFieldRow>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var source in fields.OrderBy(item => item.DisplayOrder))
            {
                var field = new DynamicBlockTemplateFieldRow
                {
                    Id = Guid.NewGuid(),
                    BlockTemplateId = template.Id,
                    Label = source.Label.Trim(),
                    FieldType = source.FieldType,
                    DisplayOrder = createdFields.Count,
                    OptionsJson = string.IsNullOrWhiteSpace(source.OptionsJson) ? "[]" : source.OptionsJson
                };
                connection.Insert(field);
                createdFields.Add(field);
            }
        }, cancellationToken);

        return new DynamicBlockTemplateDto(
            template.Id, template.Name, template.BlockName,
            createdFields.Select(field => new DynamicBlockTemplateFieldDto(
                field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson)).ToArray());
    }

    public async Task<DynamicBlockDto> AddBlockFromTemplateAsync(
        Guid templateId,
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicBlockRow? createdBlock = null;
        var createdFields = new List<DynamicFieldRow>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            var target = connection.Find<DynamicTemplateRow>(templateId);
            var source = connection.Find<DynamicBlockTemplateRow>(blockTemplateId);
            if (target is null || target.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle de fiche cible n’existe pas dans cet espace de travail.");
            if (target.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            if (source is null || source.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle de bloc n’existe pas dans cet espace de travail.");

            createdBlock = new DynamicBlockRow
            {
                Id = Guid.NewGuid(),
                TemplateId = target.Id,
                Name = source.BlockName,
                DisplayOrder = connection.Table<DynamicBlockRow>()
                    .Where(item => item.TemplateId == target.Id).Count()
            };
            connection.Insert(createdBlock);

            var sourceFields = connection.Table<DynamicBlockTemplateFieldRow>()
                .Where(item => item.BlockTemplateId == source.Id)
                .OrderBy(item => item.DisplayOrder).ToList();
            foreach (var sourceField in sourceFields)
            {
                var field = new DynamicFieldRow
                {
                    Id = Guid.NewGuid(),
                    LogicalId = Guid.NewGuid(),
                    BlockDefinitionId = createdBlock.Id,
                    Label = sourceField.Label,
                    FieldType = sourceField.FieldType,
                    DisplayOrder = createdFields.Count,
                    OptionsJson = sourceField.OptionsJson
                };
                connection.Insert(field);
                createdFields.Add(field);
            }
            target.UpdatedAt = DateTime.UtcNow;
            connection.Update(target);
        }, cancellationToken);

        return new DynamicBlockDto(
            createdBlock!.Id,
            createdBlock.Name,
            createdBlock.DisplayOrder,
            createdFields.Select(field => new DynamicFieldDto(
                field.Id, field.LogicalId, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson)).ToArray());
    }

    public async Task<DynamicBlockDto> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du bloc est obligatoire.", nameof(name));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicBlockRow? created = null;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            created = new DynamicBlockRow
            {
                Id = Guid.NewGuid(),
                TemplateId = template.Id,
                Name = name.Trim(),
                DisplayOrder = connection.Table<DynamicBlockRow>()
                    .Where(item => item.TemplateId == template.Id)
                    .Count()
            };
            connection.Insert(created);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);

        return new DynamicBlockDto(created!.Id, created.Name, created.DisplayOrder, Array.Empty<DynamicFieldDto>());
    }

    public async Task<DynamicFieldDto> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        string optionsJson = "[]",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Le libellé du champ est obligatoire.", nameof(label));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicFieldRow? created = null;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            created = new DynamicFieldRow
            {
                Id = Guid.NewGuid(),
                LogicalId = Guid.NewGuid(),
                BlockDefinitionId = block.Id,
                Label = label.Trim(),
                FieldType = fieldType,
                DisplayOrder = connection.Table<DynamicFieldRow>()
                    .Where(item => item.BlockDefinitionId == block.Id)
                    .Count(),
                OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? "[]" : optionsJson
            };
            connection.Insert(created);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);

        return new DynamicFieldDto(
            created!.Id,
            created.LogicalId,
            created.Label,
            created.FieldType,
            created.DisplayOrder,
            created.OptionsJson);
    }

    public async Task UpdateBlockAsync(
        Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du bloc est obligatoire.", nameof(name));
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            block.Name = name.Trim();
            block.DisplayOrder = displayOrder;
            connection.Update(block);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task UpdateFieldAsync(
        Guid fieldId, string label, FieldType fieldType, int displayOrder, string optionsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Le libellé du champ est obligatoire.", nameof(label));
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = connection.Find<DynamicFieldRow>(fieldId);
            var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (field is null || block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            if (field.FieldType != fieldType)
            {
                var values = connection.Table<DynamicFieldValueRow>()
                    .Where(value => value.FieldDefinitionId == fieldId)
                    .ToList();
                foreach (var value in values)
                {
                    value.ValueJson = ConvertFieldValue(field.FieldType, fieldType, value.ValueJson);
                    value.UpdatedAt = DateTime.UtcNow;
                    connection.Update(value);
                }
            }

            field.Label = label.Trim();
            field.FieldType = fieldType;
            field.DisplayOrder = displayOrder;
            field.OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? "[]" : optionsJson;
            connection.Update(field);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            EnsureTemplateHasAtMostOneRecord(connection, template.Id, workspaceId);

            connection.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                template.Id, block.Id);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
            NormalizeBlockOrder(connection, template.Id);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = connection.Find<DynamicFieldRow>(fieldId);
            var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (field is null || block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            EnsureTemplateHasAtMostOneRecord(connection, template.Id, workspaceId);

            connection.Execute(
                "DELETE FROM FieldValues WHERE FieldDefinitionId = ? " +
                "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?)",
                field.Id, template.Id);
            connection.Delete(field);
            NormalizeFieldOrder(connection, block.Id);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task MoveBlockAsync(
        Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            var blocks = connection.Table<DynamicBlockRow>()
                .Where(item => item.TemplateId == templateId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(blocks, item => item.Id == blockId, offset);
            for (var index = 0; index < blocks.Count; index++)
            {
                blocks[index].DisplayOrder = index;
                connection.Update(blocks[index]);
            }
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task MoveFieldAsync(
        Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            var fields = connection.Table<DynamicFieldRow>()
                .Where(item => item.BlockDefinitionId == blockId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(fields, item => item.Id == fieldId, offset);
            for (var index = 0; index < fields.Count; index++)
            {
                fields[index].DisplayOrder = index;
                connection.Update(fields[index]);
            }
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    private static string ConvertFieldValue(FieldType sourceType, FieldType targetType, string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || targetType == FieldType.Meetings)
            return string.Empty;

        if (sourceType == FieldType.Address && targetType == FieldType.GeoPoint)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object) return string.Empty;
                var location = document.RootElement.EnumerateObject()
                    .FirstOrDefault(property => string.Equals(property.Name, "Location", StringComparison.OrdinalIgnoreCase));
                if (location.Value.ValueKind == JsonValueKind.Object)
                {
                    var point = JsonSerializer.Deserialize<GeoPointValue>(
                        location.Value.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
                    return point is null ? string.Empty : JsonSerializer.Serialize(point, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                }
            }
            catch (JsonException) { }
            return string.Empty;
        }

        if (sourceType == FieldType.GeoPoint && targetType == FieldType.Address)
        {
            try
            {
                var point = JsonSerializer.Deserialize<GeoPointValue>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                return point is null ? string.Empty : JsonSerializer.Serialize(
                    new AddressValue { Location = point }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException) { return string.Empty; }
        }

        string text;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.String) text = root.GetString() ?? string.Empty;
            else if (root.ValueKind == JsonValueKind.Number) text = root.GetRawText();
            else if (root.ValueKind is JsonValueKind.True or JsonValueKind.False) text = root.GetBoolean() ? "true" : "false";
            else if (root.ValueKind == JsonValueKind.Object)
            {
                string Read(string name)
                {
                    foreach (var property in root.EnumerateObject())
                        if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                            return property.Value.ValueKind == JsonValueKind.String
                                ? property.Value.GetString() ?? string.Empty
                                : property.Value.ValueKind == JsonValueKind.Number ? property.Value.GetRawText() : string.Empty;
                    return string.Empty;
                }

                text = sourceType switch
                {
                    FieldType.Phone => string.Join(" ", new[] { Read("CountryCode"), Read("Number") }.Where(item => !string.IsNullOrWhiteSpace(item))),
                    FieldType.Address => Read("Address"),
                    FieldType.GeoPoint => string.Join(", ", new[] { Read("Latitude"), Read("Longitude") }.Where(item => !string.IsNullOrWhiteSpace(item))),
                    FieldType.Comment => Read("Text"),
                    FieldType.Document => Read("FilePath"),
                    _ => Read("Text")
                };
            }
            else text = string.Empty;
        }
        catch (JsonException) { text = json; }

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return targetType switch
        {
            FieldType.ShortText or FieldType.LongText or FieldType.Number or FieldType.Email or FieldType.Url or FieldType.Dropdown =>
                JsonSerializer.Serialize(text, options),
            FieldType.Comment => JsonSerializer.Serialize(new CommentValue { Text = text }, options),
            FieldType.Phone => JsonSerializer.Serialize(new PhoneNumberValue { Number = text }, options),
            FieldType.Address => JsonSerializer.Serialize(new AddressValue { Address = text }, options),
            FieldType.GeoPoint => TryParseGeoPoint(text, out var point) ? JsonSerializer.Serialize(point, options) : string.Empty,
            FieldType.Document => JsonSerializer.Serialize(new DocumentValue { FilePath = text, FileName = Path.GetFileName(text) }, options),
            FieldType.Date => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                ? JsonSerializer.Serialize(date) : string.Empty,
            FieldType.Checkbox => JsonSerializer.Serialize(
                bool.TryParse(text, out var boolean) ? boolean :
                string.Equals(text, "1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(text, "Oui", StringComparison.OrdinalIgnoreCase)),
            _ => JsonSerializer.Serialize(text, options)
        };
    }

    private static bool TryParseGeoPoint(string text, out GeoPointValue point)
    {
        point = new GeoPointValue();
        var parts = text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
            latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return false;
        point = new GeoPointValue { Latitude = latitude, Longitude = longitude };
        return true;
    }

    private static void EnsureTemplateHasAtMostOneRecord(SQLiteConnection connection, Guid templateId, Guid workspaceId)
    {
        var records = connection.Table<DynamicRecordRow>()
            .Where(record => record.TemplateId == templateId).ToList();
        if (records.Count > 1 || records.Any(record => record.WorkspaceId != workspaceId))
            throw new InvalidOperationException(
                "La structure est utilisée par plusieurs fiches. Clonez le template avant de supprimer des blocs ou champs.");
    }

    private static void NormalizeBlockOrder(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<DynamicBlockRow>()
            .Where(item => item.TemplateId == templateId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < blocks.Count; index++)
        {
            blocks[index].DisplayOrder = index;
            connection.Update(blocks[index]);
        }
    }

    private static void NormalizeFieldOrder(SQLiteConnection connection, Guid blockId)
    {
        var fields = connection.Table<DynamicFieldRow>()
            .Where(item => item.BlockDefinitionId == blockId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < fields.Count; index++)
        {
            fields[index].DisplayOrder = index;
            connection.Update(fields[index]);
        }
    }

    private static void MoveItem<T>(IList<T> items, Func<T, bool> predicate, int offset)
    {
        var currentIndex = -1;
        for (var index = 0; index < items.Count; index++)
            if (predicate(items[index])) { currentIndex = index; break; }
        if (currentIndex < 0)
            throw new InvalidOperationException("L’élément demandé n’existe pas dans ce parent.");
        var targetIndex = Math.Clamp(currentIndex + offset, 0, items.Count - 1);
        if (currentIndex == targetIndex) return;
        var item = items[currentIndex];
        items.RemoveAt(currentIndex);
        items.Insert(targetIndex, item);
    }


    public async Task<int> ApplyTemplateToClientsAsync(
        Guid templateId,
        IReadOnlyCollection<Guid>? clientIds = null,
        CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var selectedIds = clientIds?.Where(id => id != Guid.Empty).ToHashSet();
        if (selectedIds is { Count: 0 })
            return 0;

        var updatedCount = 0;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var source = connection.Find<DynamicTemplateRow>(templateId);
            if (source is null || source.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle sélectionné n’existe pas dans cet espace de travail.");
            if (source.OwnerClientId is not null || (!source.IsReusable && !source.IsSystem))
                throw new InvalidOperationException("Seuls les modèles réutilisables peuvent être propagés.");
            if (!string.Equals(source.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Seuls les modèles de type Client peuvent être propagés.");

            var clients = connection.Table<ClientRow>()
                .Where(client => client.WorkspaceId == workspaceId)
                .ToList()
                .Where(client => selectedIds is null || selectedIds.Contains(client.Id))
                .ToList();
            if (selectedIds is not null && clients.Count != selectedIds.Count)
                throw new InvalidOperationException("Un ou plusieurs contacts sélectionnés sont introuvables dans cet espace de travail.");

            var sourceBlocks = connection.Table<DynamicBlockRow>()
                .Where(block => block.TemplateId == source.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToList();
            var sourceFields = sourceBlocks
                .SelectMany(block => connection.Table<DynamicFieldRow>()
                    .Where(field => field.BlockDefinitionId == block.Id)
                    .OrderBy(field => field.DisplayOrder).ToList())
                .ToList();
            var sourceLogicalCounts = sourceFields.Where(field => field.LogicalId != Guid.Empty)
                .GroupBy(field => field.LogicalId).ToDictionary(group => group.Key, group => group.Count());
            var sourceLegacyCounts = sourceFields
                .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                .ToDictionary(group => group.Key, group => group.Count());

            foreach (var client in clients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var records = connection.Table<DynamicRecordRow>()
                    .Where(record => record.WorkspaceId == workspaceId &&
                                     record.ExternalEntityId == client.Id)
                    .ToList()
                    .Where(record => string.Equals(record.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (records.Count > 1)
                    throw new InvalidOperationException($"Le contact {client.Id} possède plusieurs fiches dynamiques. Propagation annulée pour protéger ses données.");

                var oldRecord = records.SingleOrDefault();
                DynamicTemplateRow? oldTemplate = null;
                List<DynamicFieldRow> oldFields = [];
                List<DynamicFieldValueRow> oldValues = [];
                if (oldRecord is not null)
                {
                    oldTemplate = connection.Find<DynamicTemplateRow>(oldRecord.TemplateId);
                    if (oldTemplate is null || oldTemplate.WorkspaceId != workspaceId)
                        throw new InvalidOperationException($"Le modèle actuel du contact {client.Id} est invalide ou appartient à un autre espace.");
                    var oldBlocks = connection.Table<DynamicBlockRow>()
                        .Where(block => block.TemplateId == oldTemplate.Id).ToList();
                    oldFields = oldBlocks.SelectMany(block => connection.Table<DynamicFieldRow>()
                        .Where(field => field.BlockDefinitionId == block.Id).ToList()).ToList();
                    oldValues = connection.Table<DynamicFieldValueRow>()
                        .Where(value => value.EntityRecordId == oldRecord.Id).ToList();
                }

                if (oldValues.Any(value => !oldFields.Any(field => field.Id == value.FieldDefinitionId) && !string.IsNullOrWhiteSpace(value.ValueJson)))
                    throw new InvalidOperationException($"Propagation annulée : la fiche du contact {client.Id} contient une valeur orpheline impossible à rattacher à un champ.");

                var latestValues = oldValues
                    .GroupBy(value => value.FieldDefinitionId)
                    .ToDictionary(group => group.Key,
                        group => group.OrderByDescending(value => value.UpdatedAt).ThenBy(value => value.Id).First());
                var oldByLogical = oldFields.Where(field => field.LogicalId != Guid.Empty)
                    .GroupBy(field => field.LogicalId)
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.Single());
                var oldLegacyCounts = oldFields
                    .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                    .ToDictionary(group => group.Key, group => group.Count());
                var oldByLegacy = oldFields
                    .Where(field => oldLegacyCounts[(field.FieldType, field.Label.Trim().ToUpperInvariant())] == 1)
                    .ToDictionary(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()));
                var mappedOldFieldIds = new HashSet<Guid>();
                var valuesToCopy = new Dictionary<Guid, string>();

                foreach (var targetField in sourceFields)
                {
                    DynamicFieldRow? matched = null;
                    if (targetField.LogicalId != Guid.Empty &&
                        sourceLogicalCounts.GetValueOrDefault(targetField.LogicalId) == 1)
                        oldByLogical.TryGetValue(targetField.LogicalId, out matched);

                    var key = (targetField.FieldType, Label: targetField.Label.Trim().ToUpperInvariant());
                    if (matched is null &&
                        sourceLegacyCounts.GetValueOrDefault(key) == 1 &&
                        oldLegacyCounts.GetValueOrDefault(key) == 1)
                        oldByLegacy.TryGetValue(key, out matched);

                    if (matched is not null && latestValues.TryGetValue(matched.Id, out var existingValue))
                    {
                        valuesToCopy[targetField.Id] = existingValue.ValueJson;
                        mappedOldFieldIds.Add(matched.Id);
                    }
                }

                // Do not discard any populated value that could not be matched safely.
                foreach (var oldField in oldFields)
                {
                    if (latestValues.TryGetValue(oldField.Id, out var value) &&
                        !string.IsNullOrWhiteSpace(value.ValueJson) &&
                        !mappedOldFieldIds.Contains(oldField.Id))
                        throw new InvalidOperationException(
                            $"Propagation annulée : une valeur du contact {client.Id} ne peut pas être associée sans ambiguïté au nouveau modèle (champ « {oldField.Label} »).");
                }

                var replacement = new DynamicTemplateRow
                {
                    Id = Guid.NewGuid(), WorkspaceId = workspaceId, OwnerClientId = client.Id,
                    IsReusable = false, IsSystem = false,
                    Name = $"Fiche de {client.Id:N}", EntityType = "Client",
                    CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
                };
                connection.Insert(replacement);

                var clonedFields = new List<(DynamicFieldRow Field, Guid SourceFieldId)>();
                foreach (var sourceBlock in sourceBlocks)
                {
                    var newBlock = new DynamicBlockRow
                    {
                        Id = Guid.NewGuid(), TemplateId = replacement.Id,
                        Name = sourceBlock.Name, DisplayOrder = sourceBlock.DisplayOrder
                    };
                    connection.Insert(newBlock);
                    foreach (var sourceField in sourceFields.Where(field => field.BlockDefinitionId == sourceBlock.Id))
                    {
                        var newField = new DynamicFieldRow
                        {
                            Id = Guid.NewGuid(), LogicalId = sourceField.LogicalId,
                            BlockDefinitionId = newBlock.Id, Label = sourceField.Label,
                            FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        };
                        connection.Insert(newField);
                        clonedFields.Add((newField, sourceField.Id));
                    }
                }

                var now = DateTime.UtcNow;
                var record = oldRecord ?? new DynamicRecordRow
                {
                    Id = Guid.NewGuid(), WorkspaceId = workspaceId,
                    ExternalEntityId = client.Id, EntityType = "Client", CreatedAt = now
                };
                record.TemplateId = replacement.Id;
                record.EntityType = "Client";
                record.UpdatedAt = now;
                if (oldRecord is null)
                    connection.Insert(record);
                else
                    connection.Update(record);

                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                foreach (var block in connection.Table<DynamicBlockRow>()
                    .Where(block => block.TemplateId == replacement.Id).OrderBy(block => block.DisplayOrder).ToList())
                {
                    connection.Insert(new DynamicBlockInstanceRow
                    {
                        Id = Guid.NewGuid(), EntityRecordId = record.Id,
                        BlockDefinitionId = block.Id, Name = block.Name, DisplayOrder = block.DisplayOrder
                    });
                }

                // The record ID is retained when migrating an existing contact. Clear its old values
                // before inserting the remapped values below; doing this afterwards deletes the new values too.
                if (oldRecord is not null)
                    connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ?", oldRecord.Id);

                // Retain legacy Client columns as a one-time migration source for contacts
                // that never had a dynamic record or whose old form did not contain these fields.
                foreach (var (field, sourceFieldId) in clonedFields)
                {
                    var valueJson = valuesToCopy.GetValueOrDefault(sourceFieldId);
                    if (string.IsNullOrWhiteSpace(valueJson))
                    {
                        valueJson = field.FieldType switch
                        {
                            FieldType.Phone when !string.IsNullOrWhiteSpace(client.PhoneNumber) =>
                                JsonSerializer.Serialize(new PhoneNumberValue { Number = client.PhoneNumber, IsPrimary = true }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                            FieldType.Email when !string.IsNullOrWhiteSpace(client.Email) =>
                                JsonSerializer.Serialize(new TextValue { Text = client.Email }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                            FieldType.Address when !string.IsNullOrWhiteSpace(client.Address) ||
                                                   !string.IsNullOrWhiteSpace(client.City) ||
                                                   !string.IsNullOrWhiteSpace(client.PostalCode) =>
                                JsonSerializer.Serialize(new AddressValue
                                {
                                    Address = string.Join(", ", new[] { client.Address,
                                        string.Join(" ", new[] { client.PostalCode, client.City }.Where(item => !string.IsNullOrWhiteSpace(item))),
                                        client.Country }.Where(item => !string.IsNullOrWhiteSpace(item)))
                                }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                            _ => null
                        };
                    }
                    if (!string.IsNullOrWhiteSpace(valueJson))
                        connection.Insert(new DynamicFieldValueRow
                        {
                            Id = Guid.NewGuid(), EntityRecordId = record.Id,
                            FieldDefinitionId = field.Id, ValueJson = valueJson, UpdatedAt = now
                        });
                }

                if (oldRecord is not null)
                {
                    if (oldTemplate!.OwnerClientId is not null &&
                        !connection.Table<DynamicRecordRow>().Any(item => item.TemplateId == oldTemplate.Id))
                    {
                        var oldBlocks = connection.Table<DynamicBlockRow>()
                            .Where(block => block.TemplateId == oldTemplate.Id).ToList();
                        foreach (var oldBlock in oldBlocks)
                        {
                            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", oldBlock.Id);
                            connection.Delete(oldBlock);
                        }
                        connection.Delete(oldTemplate);
                    }
                }
                updatedCount++;
            }
        }, cancellationToken);
        return updatedCount;
    }

    public async Task<Guid> CreateClientWithDraftAsync(
        Client client,
        IReadOnlyList<DynamicDraftBlockInput> blocks,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(fieldValues);
        if (client.Id == Guid.Empty)
            throw new ArgumentException("L'identifiant du contact est obligatoire.", nameof(client));

        var draftFields = blocks.SelectMany(block => block.Fields).ToList();
        if (draftFields.Any(field => field.DraftFieldId == Guid.Empty) ||
            draftFields.Select(field => field.DraftFieldId).Distinct().Count() != draftFields.Count ||
            fieldValues.Keys.Any(id => draftFields.All(field => field.DraftFieldId != id)))
            throw new InvalidOperationException("La structure de la fiche contient des champs invalides ou dupliqués.");

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<ClientRow>(), cancellationToken);

        var workspaceId = _workspaceContext.WorkspaceId;
        var now = DateTime.UtcNow;
        client.WorkspaceId = workspaceId;
        client.CreatedAt = client.CreatedAt == default ? now : client.CreatedAt;
        client.UpdatedAt = now;

        var template = new DynamicTemplateRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            OwnerClientId = client.Id,
            IsReusable = false,
            IsSystem = false,
            Name = $"Fiche de {client.Id:N}",
            EntityType = "Client",
            CreatedAt = now,
            UpdatedAt = now
        };
        var record = new DynamicRecordRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            TemplateId = template.Id,
            ExternalEntityId = client.Id,
            EntityType = template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _database.ExecuteTransactionAsync(connection =>
        {
            if (_workspaceContext.WorkspaceId != workspaceId)
                throw new InvalidOperationException("L'espace de travail actif a changé.");
            if (connection.Find<ClientRow>(client.Id) is not null)
                throw new InvalidOperationException("Un contact portant cet identifiant existe déjà dans cet espace de travail.");

            connection.Insert(ClientMapper.ToRow(client));
            connection.Insert(template);
            connection.Insert(record);

            var clonedFields = new Dictionary<Guid, Guid>();
            foreach (var draftBlock in blocks.OrderBy(item => item.DisplayOrder))
            {
                if (string.IsNullOrWhiteSpace(draftBlock.Name))
                    throw new InvalidOperationException("Chaque bloc doit posséder un nom.");

                var block = new DynamicBlockRow
                {
                    Id = Guid.NewGuid(),
                    TemplateId = template.Id,
                    Name = draftBlock.Name.Trim(),
                    DisplayOrder = draftBlock.DisplayOrder
                };
                connection.Insert(block);
                connection.Insert(new DynamicBlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                });

                foreach (var draftField in draftBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    if (string.IsNullOrWhiteSpace(draftField.Label))
                        throw new InvalidOperationException("Chaque champ doit posséder un libellé.");
                    var field = new DynamicFieldRow
                    {
                        Id = Guid.NewGuid(),
                        LogicalId = draftField.LogicalId == Guid.Empty ? Guid.NewGuid() : draftField.LogicalId,
                        BlockDefinitionId = block.Id,
                        Label = draftField.Label.Trim(),
                        FieldType = draftField.FieldType,
                        DisplayOrder = draftField.DisplayOrder,
                        OptionsJson = string.IsNullOrWhiteSpace(draftField.OptionsJson) ? "[]" : draftField.OptionsJson
                    };
                    connection.Insert(field);
                    clonedFields.Add(draftField.DraftFieldId, field.Id);
                }
            }

            foreach (var (draftFieldId, valueJson) in fieldValues)
            {
                connection.Insert(new DynamicFieldValueRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    FieldDefinitionId = clonedFields[draftFieldId],
                    ValueJson = valueJson,
                    UpdatedAt = now
                });
            }
        }, cancellationToken);

        return template.Id;
    }

    public async Task<Guid> CreateRecordAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var recordId = Guid.NewGuid();
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");

            var now = DateTime.UtcNow;
            connection.Insert(new DynamicRecordRow
            {
                Id = recordId,
                WorkspaceId = workspaceId,
                TemplateId = template.Id,
                ExternalEntityId = Guid.Empty,
                EntityType = template.EntityType,
                CreatedAt = now,
                UpdatedAt = now
            });
            CreateMissingBlockInstances(connection, recordId, template.Id);
        }, cancellationToken);
        return recordId;
    }

    public async Task<Guid> GetOrCreateRecordAsync(
        Guid externalEntityId,
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        if (externalEntityId == Guid.Empty)
            throw new ArgumentException("L’identifiant de l’entité externe est obligatoire.", nameof(externalEntityId));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var recordId = Guid.Empty;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");

            var existing = connection.Table<DynamicRecordRow>()
                .Where(item => item.WorkspaceId == workspaceId && item.ExternalEntityId == externalEntityId)
                .OrderByDescending(item => item.UpdatedAt)
                .ThenBy(item => item.Id)
                .FirstOrDefault();
            if (existing is not null)
            {
                if (existing.TemplateId != templateId)
                    throw new InvalidOperationException(
                        "Cette fiche possède déjà des données associées à un autre modèle. " +
                        "Le changement de modèle est bloqué tant qu’une migration qui conserve ces données n’est pas disponible.");

                recordId = existing.Id;
                CreateMissingBlockInstances(connection, existing.Id, existing.TemplateId);
                return;
            }

            recordId = Guid.NewGuid();
            var now = DateTime.UtcNow;
            connection.Insert(new DynamicRecordRow
            {
                Id = recordId,
                WorkspaceId = workspaceId,
                TemplateId = template.Id,
                ExternalEntityId = externalEntityId,
                EntityType = template.EntityType,
                CreatedAt = now,
                UpdatedAt = now
            });
            CreateMissingBlockInstances(connection, recordId, template.Id);
        }, cancellationToken);

        if (recordId == Guid.Empty)
            throw new InvalidOperationException("La création ou la récupération de la fiche a échoué.");
        return recordId;
    }

    // Idempotent and additive: existing instances and all field values are left untouched.
    private static void CreateMissingBlockInstances(
        SQLiteConnection connection,
        Guid recordId,
        Guid templateId)
    {
        var definitions = connection.Table<DynamicBlockRow>()
            .Where(item => item.TemplateId == templateId)
            .OrderBy(item => item.DisplayOrder)
            .ToList();
        var existingDefinitionIds = connection.Table<DynamicBlockInstanceRow>()
            .Where(item => item.EntityRecordId == recordId)
            .ToList()
            .Select(item => item.BlockDefinitionId)
            .ToHashSet();

        foreach (var definition in definitions.Where(item => !existingDefinitionIds.Contains(item.Id)))
        {
            connection.Insert(new DynamicBlockInstanceRow
            {
                Id = Guid.NewGuid(),
                EntityRecordId = recordId,
                BlockDefinitionId = definition.Id,
                Name = definition.Name,
                DisplayOrder = definition.DisplayOrder
            });
        }
    }

    public async Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();

        if (values.Count == 0)
            return;

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);

        // Reads and writes share the same additive schema initializer.
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);

        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<DynamicRecordRow>(recordId);
            if (record is null || record.WorkspaceId != workspaceId)
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");

            foreach (var (fieldDefinitionId, valueJson) in values)
            {
                var field = connection.Find<DynamicFieldRow>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);

                if (template is null ||
                    template.WorkspaceId != workspaceId ||
                    template.Id != record.TemplateId)
                {
                    throw new InvalidOperationException(
                        "La fiche ou le champ demandé n’existe pas dans cet espace de travail.");
                }

                var currentValue = connection.Table<DynamicFieldValueRow>()
                    .Where(item => item.EntityRecordId == recordId &&
                                   item.FieldDefinitionId == fieldDefinitionId)
                    .OrderByDescending(item => item.UpdatedAt)
                    .ThenBy(item => item.Id)
                    .FirstOrDefault();

                var now = DateTime.UtcNow;
                if (currentValue is null)
                {
                    connection.Insert(new DynamicFieldValueRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = now
                    });
                }
                else
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson,
                        now,
                        currentValue.Id,
                        recordId,
                        fieldDefinitionId);
                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            "La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                }
            }

            record.UpdatedAt = DateTime.UtcNow;
            connection.Update(record);
        }, cancellationToken);
    }
}
