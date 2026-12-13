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
    private readonly SqliteClientTemplateDistributionService _templateDistribution;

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
        _templateDistribution = new SqliteClientTemplateDistributionService(
            database, workspaceContext, ensureInitialized, ensureClientTable, getTemplate);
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

internal Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default) =>
        _templateDistribution.SaveClientTemplateAsync(clientTemplateId, name, cancellationToken);

    internal Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _templateDistribution.ApplyTemplateToAllClientsAsync(templateId, cancellationToken);

    internal Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        _templateDistribution.ApplyTemplateToClientsAsync(templateId, clientIds, cancellationToken);


}
