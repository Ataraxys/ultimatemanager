using System.Text.Json;
using SQLite;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns Contacts-specific dynamic-form orchestration. It shares the application's
/// SQLite coordinator, workspace context and initialization lifecycle.
/// </summary>
public sealed class SqliteClientDynamicFormOperations
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<CancellationToken, Task> _ensureClientTable;
    private readonly Func<Guid, Task> _ensureMeetingsObject;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;
    private readonly Func<Guid, CancellationToken, Task<EntityRecordModel?>> _getRecord;

    public SqliteClientDynamicFormOperations(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, Task> ensureMeetingsObject,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        Func<Guid, CancellationToken, Task<EntityRecordModel?>> getRecord)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _ensureClientTable = ensureClientTable;
        _ensureMeetingsObject = ensureMeetingsObject;
        _getTemplate = getTemplate;
        _getRecord = getRecord;
    }

public async Task<TemplateDefinition> EnsureClientTemplateAsync(
        Guid externalEntityId,
        Guid sourceTemplateId,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        TemplateDefinition? source;
        if (sourceTemplateId == Guid.Empty)
        {
            var defaultTemplate = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId && template.IsSystem)
                .FirstOrDefaultAsync(), cancellationToken);
            source = defaultTemplate is null
                ? null
                : await _getTemplate(defaultTemplate.Id, cancellationToken);
        }
        else
        {
            source = await _getTemplate(sourceTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template source est introuvable.");
        }
        var now = DateTime.UtcNow;
        var clientTemplate = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerEntityId = externalEntityId,
            OwnerEntityType = "Client",
            IsReusable = false,
            Name = $"Fiche de {externalEntityId:N}",
            EntityType = source?.Template.EntityType ?? "Client",
            CreatedAt = now,
            UpdatedAt = now
        };
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            TemplateId = clientTemplate.Id,
            ExternalEntityId = externalEntityId,
            EntityType = clientTemplate.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };

        EntityRecord? existingRecord = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            existingRecord = connection.Table<EntityRecord>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId &&
                                 record.ExternalEntityId == externalEntityId)
                .OrderByDescending(record => record.UpdatedAt)
                .FirstOrDefault();
            if (existingRecord is not null)
            {
                return;
            }

            connection.Insert(clientTemplate);
            var instances = new List<BlockInstance>();
            if (source is not null)
            {
                foreach (var sourceBlock in source.Blocks)
                {
                    var block = new BlockDefinition
                    {
                        Id = Guid.NewGuid(),
                        TemplateId = clientTemplate.Id,
                        Name = sourceBlock.Block.Name,
                        DisplayOrder = sourceBlock.Block.DisplayOrder
                    };
                    connection.Insert(block);
                    instances.Add(new BlockInstance
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = block.Id,
                        Name = block.Name,
                        DisplayOrder = block.DisplayOrder
                    });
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
            }
            else
            {
                var addressBlock = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clientTemplate.Id,
                    Name = "Adresse",
                    DisplayOrder = 0
                };
                connection.Insert(addressBlock);
                instances.Add(new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = addressBlock.Id,
                    Name = addressBlock.Name,
                    DisplayOrder = addressBlock.DisplayOrder
                });
                connection.Insert(new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = addressBlock.Id,
                    Label = "Adresse",
                    FieldType = FieldType.Address,
                    DisplayOrder = 0
                });
            }

            connection.Insert(record);
            foreach (var instance in instances)
            {
                connection.Insert(instance);
            }
        }, cancellationToken);

        if (existingRecord is not null)
        {
            await EnsureExistingRecordTemplateAsync(existingRecord, cancellationToken);
            await _ensureMeetingsObject(existingRecord.TemplateId);
            return await _getTemplate(existingRecord.TemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template de la fiche client n’a pas pu être restauré.");
        }

        return await _getTemplate(clientTemplate.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template de la fiche client est introuvable.");
    }

private async Task EnsureExistingRecordTemplateAsync(
        EntityRecord record,
        CancellationToken cancellationToken)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var currentRecord = connection.Find<EntityRecord>(record.Id);
            if (currentRecord is null || currentRecord.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("La fiche client n’existe plus dans cet espace de travail.");
            }

            if (currentRecord.TemplateId == Guid.Empty)
            {
                throw new InvalidOperationException("La fiche client ne contient pas d’identifiant de template valide.");
            }

            var template = connection.Find<EntityTemplate>(currentRecord.TemplateId);
            if (template is not null)
            {
                if (template.WorkspaceId != currentRecord.WorkspaceId)
                {
                    throw new InvalidOperationException(
                        "Le template associé à cette fiche appartient à un autre espace de travail.");
                }

                return;
            }

            // Restore only the missing parent row. Reusing the original ID keeps
            // any surviving block definitions and field values associated.
            var now = DateTime.UtcNow;
            connection.Insert(new EntityTemplate
            {
                Id = currentRecord.TemplateId,
                WorkspaceId = currentRecord.WorkspaceId,
                OwnerEntityId = currentRecord.ExternalEntityId == Guid.Empty
                    ? null
                    : currentRecord.ExternalEntityId,
                OwnerEntityType = currentRecord.ExternalEntityId == Guid.Empty ? string.Empty : "Client",
                IsReusable = false,
                Name = $"Fiche de {currentRecord.ExternalEntityId:N}",
                EntityType = string.IsNullOrWhiteSpace(currentRecord.EntityType)
                    ? "Client"
                    : currentRecord.EntityType,
                CreatedAt = currentRecord.CreatedAt == default ? now : currentRecord.CreatedAt,
                UpdatedAt = now
            });
        }, cancellationToken);
    }

public async Task<EntityRecordModel> CreateClientWithDraftAsync(
        Client client,
        TemplateDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(fieldValues);
        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);

        var sourceFields = draft.Blocks.SelectMany(block => block.Fields).ToList();
        if (sourceFields.Select(field => field.Id).Distinct().Count() != sourceFields.Count ||
            fieldValues.Keys.Any(fieldId => sourceFields.All(field => field.Id != fieldId)))
        {
            throw new InvalidOperationException("La structure de la fiche contient des champs invalides ou dupliqués.");
        }

        var now = DateTime.UtcNow;
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        client.CreatedAt = client.CreatedAt == default ? now : client.CreatedAt;
        client.UpdatedAt = now;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerEntityId = client.Id,
            OwnerEntityType = "Client",
            IsReusable = false,
            Name = $"Fiche de {client.Id:N}",
            EntityType = string.IsNullOrWhiteSpace(draft.Template.EntityType) ? "Client" : draft.Template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            TemplateId = template.Id,
            ExternalEntityId = client.Id,
            EntityType = template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var clonedFields = new Dictionary<Guid, Guid>();

        await _database.ExecuteTransactionAsync(connection =>
        {
            if (connection.Find<Client>(client.Id) is not null)
            {
                throw new InvalidOperationException("Un client portant cet identifiant existe déjà.");
            }

            connection.Insert(client);
            connection.Insert(template);
            connection.Insert(record);
            foreach (var draftBlock in draft.Blocks.OrderBy(item => item.Block.DisplayOrder))
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = template.Id,
                    Name = draftBlock.Block.Name.Trim(),
                    DisplayOrder = draftBlock.Block.DisplayOrder
                };
                connection.Insert(block);
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                });

                foreach (var draftField in draftBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    var field = new FieldDefinition
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = block.Id,
                        Label = draftField.Label.Trim(),
                        FieldType = draftField.FieldType,
                        DisplayOrder = draftField.DisplayOrder,
                        OptionsJson = draftField.OptionsJson
                    };
                    connection.Insert(field);
                    clonedFields.Add(draftField.Id, field.Id);
                }
            }

            foreach (var (draftFieldId, valueJson) in fieldValues)
            {
                connection.Insert(new FieldValue
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    FieldDefinitionId = clonedFields[draftFieldId],
                    ValueJson = valueJson,
                    UpdatedAt = now
                });
            }
        }, cancellationToken);

        return await _getRecord(record.Id, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable.");
    }

public async Task<TemplateDefinition> SaveClientTemplateAsync(
        Guid clientTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        }

        var source = await _getTemplate(clientTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure du contact n’existe pas dans cet espace de travail.");
        if (source.Template.OwnerEntityId is null || source.Template.OwnerEntityType != "Client")
        {
            throw new InvalidOperationException("Seule la structure privée d’un contact peut être sauvegardée comme modèle.");
        }

        var now = DateTime.UtcNow;
        var reusable = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerEntityId = null,
            OwnerEntityType = string.Empty,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = source.Template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(reusable);
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = reusable.Id,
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

        return await _getTemplate(reusable.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sauvegardé est introuvable.");
    }

public Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        ApplyTemplateToClientsCoreAsync(templateId, null, cancellationToken);

    public Task<int> ApplyTemplateToClientsAsync(
        Guid templateId,
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clientIds);
        return ApplyTemplateToClientsCoreAsync(templateId, clientIds, cancellationToken);
    }

private async Task<int> ApplyTemplateToClientsCoreAsync(
        Guid templateId,
        IReadOnlyCollection<Guid>? clientIds,
        CancellationToken cancellationToken)
    {
        var source = await _getTemplate(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné est introuvable.");
        if (source.Template.OwnerEntityId is not null)
            throw new InvalidOperationException("Seuls les modèles réutilisables peuvent être propagés.");
        if (!string.Equals(source.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Seuls les modèles de type Client peuvent être propagés aux clients.");

        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        var targetIds = clientIds?.Where(id => id != Guid.Empty).ToHashSet();
        if (targetIds is { Count: 0 }) return 0;
        var updatedCount = 0;
        await _database.ExecuteTransactionAsync(connection =>
        {
            // Include legacy clients that have not yet opened their dynamic record.
            var clients = connection.Table<Client>()
                .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
                .ToList()
                .Where(client => targetIds is null || targetIds.Contains(client.Id))
                .ToList();
            foreach (var client in clients)
            {
                if (connection.Table<EntityRecord>().Any(record =>
                        record.WorkspaceId == _workspaceContext.WorkspaceId &&
                        record.ExternalEntityId == client.Id))
                    continue;

                var now = DateTime.UtcNow;
                var record = new EntityRecord
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = _workspaceContext.WorkspaceId,
                    TemplateId = source.Template.Id,
                    ExternalEntityId = client.Id,
                    EntityType = "Client",
                    CreatedAt = now,
                    UpdatedAt = now
                };
                connection.Insert(record);
                foreach (var block in source.Blocks.OrderBy(item => item.Block.DisplayOrder))
                {
                    connection.Insert(new BlockInstance
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = block.Block.Id,
                        Name = block.Block.Name,
                        DisplayOrder = block.Block.DisplayOrder
                    });
                }
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId && record.EntityType == "Client")
                .ToList()
                .Where(record => targetIds is null || targetIds.Contains(record.ExternalEntityId))
                .ToList();
            var uniqueSourceKeys = source.Blocks.SelectMany(block => block.Fields)
                .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                .Where(group => group.Count() == 1)
                .Select(group => group.Key)
                .ToHashSet();
            foreach (var record in records)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var oldTemplate = connection.Find<EntityTemplate>(record.TemplateId);
                if (oldTemplate is null) continue;
                var oldBlocks = connection.Table<BlockDefinition>().Where(block => block.TemplateId == oldTemplate.Id).ToList();
                var oldFields = oldBlocks.SelectMany(block => connection.Table<FieldDefinition>().Where(field => field.BlockDefinitionId == block.Id).ToList()).ToList();
                var oldValues = connection.Table<FieldValue>().Where(value => value.EntityRecordId == record.Id).ToList();
                var uniqueOldFields = oldFields
                    .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                    .Where(group => group.Count() == 1)
                    .Select(group => group.Single());
                var oldValueByKey = uniqueOldFields
                    .Join(oldValues, field => field.Id, value => value.FieldDefinitionId, (field, value) => new { Key = (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()), value.ValueJson })
                    .ToDictionary(item => item.Key, item => item.ValueJson);

                var now = DateTime.UtcNow;
                var replacement = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, OwnerEntityId = record.ExternalEntityId, OwnerEntityType = "Client", IsReusable = false, Name = $"Fiche de {record.ExternalEntityId:N}", EntityType = source.Template.EntityType, CreatedAt = now, UpdatedAt = now };
                connection.Insert(replacement);
                foreach (var sourceBlock in source.Blocks.OrderBy(item => item.Block.DisplayOrder))
                {
                    var newBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = replacement.Id, Name = sourceBlock.Block.Name, DisplayOrder = sourceBlock.Block.DisplayOrder };
                    connection.Insert(newBlock);
                    foreach (var sourceField in sourceBlock.Fields.OrderBy(item => item.DisplayOrder))
                    {
                        var newField = new FieldDefinition
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = newBlock.Id,
                            Label = sourceField.Label,
                            FieldType = sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        };
                        connection.Insert(newField);
                        var key = (sourceField.FieldType, Label: sourceField.Label.Trim().ToUpperInvariant());
                        string? valueJson = null;
                        if (uniqueSourceKeys.Contains(key))
                            oldValueByKey.TryGetValue(key, out valueJson);
                        if (valueJson is null)
                        {
                            var legacyClient = connection.Find<Client>(record.ExternalEntityId);
                            if (legacyClient is not null)
                            {
                                valueJson = sourceField.FieldType switch
                                {
                                    FieldType.Phone when !string.IsNullOrWhiteSpace(legacyClient.PhoneNumber) =>
                                        JsonSerializer.Serialize(new PhoneNumberValue { Number = legacyClient.PhoneNumber, IsPrimary = true }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                                    FieldType.Email when !string.IsNullOrWhiteSpace(legacyClient.Email) =>
                                        JsonSerializer.Serialize(new TextValue { Text = legacyClient.Email }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                                    FieldType.Address when !string.IsNullOrWhiteSpace(legacyClient.Address) ||
                                                           !string.IsNullOrWhiteSpace(legacyClient.City) ||
                                                           !string.IsNullOrWhiteSpace(legacyClient.PostalCode) =>
                                        JsonSerializer.Serialize(new AddressValue
                                        {
                                            Address = string.Join(", ", new[]
                                            {
                                                legacyClient.Address,
                                                string.Join(" ", new[] { legacyClient.PostalCode, legacyClient.City }.Where(item => !string.IsNullOrWhiteSpace(item))),
                                                legacyClient.Country
                                            }.Where(item => !string.IsNullOrWhiteSpace(item)))
                                        }, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                                    _ => null
                                };
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(valueJson))
                            connection.Insert(new FieldValue { Id = Guid.NewGuid(), EntityRecordId = record.Id, FieldDefinitionId = newField.Id, ValueJson = valueJson, UpdatedAt = now });
                    }
                }

                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                foreach (var block in connection.Table<BlockDefinition>().Where(item => item.TemplateId == replacement.Id).ToList())
                    connection.Insert(new BlockInstance { Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = block.Id, Name = block.Name, DisplayOrder = block.DisplayOrder });
                connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ? AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId IN (SELECT Id FROM BlockDefinitions WHERE TemplateId = ?))", record.Id, oldTemplate.Id);
                record.TemplateId = replacement.Id;
                record.EntityType = replacement.EntityType;
                record.UpdatedAt = now;
                connection.Update(record);
                if (oldTemplate.OwnerEntityId is not null && oldTemplate.OwnerEntityType == "Client" &&
                    !connection.Table<EntityRecord>().Any(item => item.TemplateId == oldTemplate.Id))
                {
                    DeleteTemplateDefinitions(connection, oldTemplate.Id);
                    connection.Delete(oldTemplate);
                }
                updatedCount++;
            }
        }, cancellationToken);
        return updatedCount;
    }


    private static void DeleteFieldValuesForBlock(SQLiteConnection connection, BlockDefinition block)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
            "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
            block.TemplateId,
            block.Id);
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .ToList();
        foreach (var block in blocks)
        {
            DeleteFieldValuesForBlock(connection, block);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
        }
    }
}
