using System.Text.Json;
using SQLite;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns propagation of reusable contact templates and conversion of private
/// contact structures into reusable templates.
/// </summary>
internal sealed class SqliteClientTemplateDistributionService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<CancellationToken, Task> _ensureClientTable;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;

    public SqliteClientTemplateDistributionService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _ensureClientTable = ensureClientTable;
        _getTemplate = getTemplate;
    }

    internal async Task<TemplateDefinition> SaveClientTemplateAsync(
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
    
    internal Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
            ApplyTemplateToClientsCoreAsync(templateId, null, cancellationToken);
    
        internal Task<int> ApplyTemplateToClientsAsync(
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
