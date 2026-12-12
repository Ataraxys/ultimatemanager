using System.Text.Json;
using System.Globalization;
using SQLite;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence.Mappers;

using UltimateManager.Infrastructure.Persistence;

namespace UltimateManager.Services;

public sealed class SqliteDynamicFormService : IDynamicFormService, IAsyncDisposable
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteDynamicFormService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _initializationTask = new Lazy<Task>(InitializeAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var snapshot = await _database.ReadAsync(async connection =>
        {
            var templates = await connection.Table<EntityTemplate>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                                   (template.IsReusable || template.IsSystem) &&
                                   template.OwnerClientId == null)
                .OrderBy(template => template.Name)
                .ToListAsync();
            var blocks = await connection.QueryAsync<BlockDefinition>(
                "SELECT b.* FROM BlockDefinitions b INNER JOIN EntityTemplates t ON t.Id = b.TemplateId WHERE t.WorkspaceId = ? AND (t.IsReusable = 1 OR t.IsSystem = 1) AND t.OwnerClientId IS NULL",
                _workspaceContext.WorkspaceId);
            var fields = await connection.QueryAsync<FieldDefinition>(
                "SELECT f.* FROM FieldDefinitions f INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId INNER JOIN EntityTemplates t ON t.Id = b.TemplateId WHERE t.WorkspaceId = ? AND (t.IsReusable = 1 OR t.IsSystem = 1) AND t.OwnerClientId IS NULL",
                _workspaceContext.WorkspaceId);
            return (templates, blocks, fields);
        }, cancellationToken);

        var blocksByTemplate = snapshot.blocks
            .GroupBy(block => block.TemplateId)
            .ToDictionary(group => group.Key, group => group.OrderBy(block => block.DisplayOrder).ToList());
        var fieldsByBlock = snapshot.fields
            .GroupBy(field => field.BlockDefinitionId)
            .ToDictionary(group => group.Key, group => group.OrderBy(field => field.DisplayOrder).ToList());

        return snapshot.templates.Select(template => new TemplateDefinition
        {
            Template = template,
            Blocks = blocksByTemplate.TryGetValue(template.Id, out var blocks)
                ? blocks.Select(block => new BlockDefinitionModel
                {
                    Block = block,
                    Fields = fieldsByBlock.GetValueOrDefault(block.Id) ?? []
                }).ToList()
                : []
        }).ToList();
    }

    public async Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<EntityTemplate>(templateId), cancellationToken);
        return template is null || template.WorkspaceId != _workspaceContext.WorkspaceId
            ? null
            : await LoadTemplateAsync(template, cancellationToken);
    }

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(
        Guid externalEntityId,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var record = await _database.ReadAsync(connection => connection.Table<EntityRecord>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
                           item.ExternalEntityId == externalEntityId)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync(), cancellationToken);
        return record is null ? null : await GetRecordAsync(record.Id, cancellationToken);
    }

    public async Task<TemplateDefinition> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default,
        Guid? ownerClientId = null)
    {
        var source = await GetTemplateAsync(sourceTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le template source est introuvable.");
        var clone = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerClientId = ownerClientId,
            IsReusable = ownerClientId is null,
            Name = name.Trim(),
            EntityType = source.Template.EntityType,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(clone);
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Block.Name,
                    DisplayOrder = sourceBlock.Block.DisplayOrder
                };
                connection.Insert(block);
                foreach (var sourceField in sourceBlock.Fields)
                {
                    connection.Insert(new FieldDefinition
                    {
                        Id = Guid.NewGuid(),
                        LogicalId = sourceField.LogicalId,
                        BlockDefinitionId = block.Id,
                        Label = sourceField.Label,
                        FieldType = sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        IsRequired = sourceField.IsRequired,
                        OptionsJson = sourceField.OptionsJson
                    });
                }
            }
        }, cancellationToken);

        return await GetTemplateAsync(clone.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template cloné est introuvable.");
    }

    public async Task<TemplateDefinition> EnsureClientTemplateAsync(
        Guid externalEntityId,
        Guid sourceTemplateId,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        TemplateDefinition? source;
        if (sourceTemplateId == Guid.Empty)
        {
            var defaultTemplate = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId && template.IsSystem)
                .FirstOrDefaultAsync(), cancellationToken);
            source = defaultTemplate is null
                ? null
                : await GetTemplateAsync(defaultTemplate.Id, cancellationToken);
        }
        else
        {
            source = await GetTemplateAsync(sourceTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template source est introuvable.");
        }
        var now = DateTime.UtcNow;
        var clientTemplate = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerClientId = externalEntityId,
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
                            LogicalId = sourceField.LogicalId,
                            BlockDefinitionId = block.Id,
                            Label = sourceField.Label,
                            FieldType = sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            IsRequired = sourceField.IsRequired,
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
            await EnsureMeetingsObjectAsync(existingRecord.TemplateId);
            return await GetTemplateAsync(existingRecord.TemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template de la fiche client n’a pas pu être restauré.");
        }

        return await GetTemplateAsync(clientTemplate.Id, cancellationToken)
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
                OwnerClientId = currentRecord.ExternalEntityId == Guid.Empty
                    ? null
                    : currentRecord.ExternalEntityId,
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
        await EnsureInitializedAsync(cancellationToken);
        await EnsureClientTableAsync(cancellationToken);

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
            OwnerClientId = client.Id,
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
            if (connection.Find<ClientRow>(client.Id) is not null)
            {
                throw new InvalidOperationException("Un client portant cet identifiant existe déjà.");
            }

            connection.Insert(ClientMapper.ToRow(client));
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
                        LogicalId = draftField.LogicalId,
                        BlockDefinitionId = block.Id,
                        Label = draftField.Label.Trim(),
                        FieldType = draftField.FieldType,
                        DisplayOrder = draftField.DisplayOrder,
                        IsRequired = draftField.IsRequired,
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

        return await GetRecordAsync(record.Id, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable.");
    }

    public async Task<TemplateDefinition> CreateTemplateAsync(
        string name,
        string entityType = "Client",
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            EntityType = entityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(template), cancellationToken);
        return await LoadTemplateAsync(template, cancellationToken);
    }

    public async Task<TemplateDefinition> SaveClientTemplateAsync(
        Guid clientTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        }

        var source = await GetTemplateAsync(clientTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure du contact n’existe pas dans cet espace de travail.");
        if (source.Template.OwnerClientId is null)
        {
            throw new InvalidOperationException("Seule la structure privée d’un contact peut être sauvegardée comme modèle.");
        }

        var now = DateTime.UtcNow;
        var reusable = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerClientId = null,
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
                        LogicalId = sourceField.LogicalId,
                        BlockDefinitionId = block.Id,
                        Label = sourceField.Label,
                        FieldType = sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        IsRequired = sourceField.IsRequired,
                        OptionsJson = sourceField.OptionsJson
                    });
                }
            }
        }, cancellationToken);

        return await GetTemplateAsync(reusable.Id, cancellationToken)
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
        var source = await GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné est introuvable.");
        if (source.Template.OwnerClientId is not null)
            throw new InvalidOperationException("Seuls les modèles réutilisables peuvent être propagés.");
        if (!string.Equals(source.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Seuls les modèles de type Client peuvent être propagés aux clients.");

        await EnsureInitializedAsync(cancellationToken);
        await EnsureClientTableAsync(cancellationToken);
        var targetIds = clientIds?.Where(id => id != Guid.Empty).ToHashSet();
        if (targetIds is { Count: 0 }) return 0;
        var updatedCount = 0;
        await _database.ExecuteTransactionAsync(connection =>
        {
            // Include legacy clients that have not yet opened their dynamic record.
            var clients = connection.Table<ClientRow>()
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
            foreach (var record in records)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var oldTemplate = connection.Find<EntityTemplate>(record.TemplateId);
                if (oldTemplate is null) continue;
                var oldBlocks = connection.Table<BlockDefinition>().Where(block => block.TemplateId == oldTemplate.Id).ToList();
                var oldFields = oldBlocks.SelectMany(block => connection.Table<FieldDefinition>().Where(field => field.BlockDefinitionId == block.Id).ToList()).ToList();
                var oldValues = connection.Table<FieldValue>().Where(value => value.EntityRecordId == record.Id).ToList();
                var oldValuesByLogicalId = oldFields
                    .Join(oldValues, field => field.Id, value => value.FieldDefinitionId,
                        (field, value) => new { field.Id, field.LogicalId, value.ValueJson, value.UpdatedAt })
                    .GroupBy(item => item.LogicalId)
                    .Where(group => group.Key != Guid.Empty && group.Select(item => item.Id).Distinct().Count() == 1)
                    .ToDictionary(
                        group => group.Key,
                        group => group.OrderByDescending(item => item.UpdatedAt).First().ValueJson);

                // Compatibility fallback for records created before LogicalId existed.
                // A legacy type/label match is used only when it is unique on both sides.
                var oldValuesByLegacyKey = oldFields
                    .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                    .Where(group => group.Count() == 1)
                    .Select(group => group.Single())
                    .Join(oldValues, field => field.Id, value => value.FieldDefinitionId,
                        (field, value) => new { Key = (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()), value.ValueJson, value.UpdatedAt })
                    .GroupBy(item => item.Key)
                    .ToDictionary(
                        group => group.Key,
                        group => group.OrderByDescending(item => item.UpdatedAt).First().ValueJson);
                var sourceFields = source.Blocks.SelectMany(block => block.Fields).ToList();
                var sourceLogicalIds = sourceFields
                    .Where(field => field.LogicalId != Guid.Empty)
                    .Select(field => field.LogicalId)
                    .ToHashSet();
                var sourceKeyCounts = sourceFields
                    .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                    .ToDictionary(group => group.Key, group => group.Count());
                var oldKeyCounts = oldFields
                    .GroupBy(field => (field.FieldType, Label: field.Label.Trim().ToUpperInvariant()))
                    .ToDictionary(group => group.Key, group => group.Count());
                var uniqueSourceKeys = sourceKeyCounts
                    .Where(item => item.Value == 1)
                    .Select(item => item.Key)
                    .ToHashSet();

                // Never silently discard populated legacy values when several fields
                // have the same type and blank/duplicate label. Abort the whole transaction
                // so the original template and values remain intact for manual reconciliation.
                var hasAmbiguousUnmappedValues = oldFields
                    .Join(oldValues, field => field.Id, value => value.FieldDefinitionId,
                        (field, value) => new { Field = field, value.ValueJson })
                    .Where(item => !string.IsNullOrWhiteSpace(item.ValueJson) &&
                                   (!sourceLogicalIds.Contains(item.Field.LogicalId) ||
                                    !oldValuesByLogicalId.ContainsKey(item.Field.LogicalId)))
                    .Any(item =>
                    {
                        var key = (item.Field.FieldType, Label: item.Field.Label.Trim().ToUpperInvariant());
                        return sourceKeyCounts.TryGetValue(key, out var sourceCount) &&
                               sourceCount > 0 &&
                               (sourceCount > 1 || oldKeyCounts.GetValueOrDefault(key) > 1);
                    });
                if (hasAmbiguousUnmappedValues)
                {
                    throw new InvalidOperationException(
                        "Propagation interrompue pour protéger les données : plusieurs champs de même type ont un libellé identique ou vide. Attribuez-leur des libellés distincts ou vérifiez leurs valeurs avant de relancer.");
                }

                var now = DateTime.UtcNow;
                var replacement = new EntityTemplate { Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, OwnerClientId = record.ExternalEntityId, IsReusable = false, Name = $"Fiche de {record.ExternalEntityId:N}", EntityType = source.Template.EntityType, CreatedAt = now, UpdatedAt = now };
                connection.Insert(replacement);
                foreach (var sourceBlock in source.Blocks.OrderBy(item => item.Block.DisplayOrder))
                {
                    var newBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = replacement.Id, Name = sourceBlock.Block.Name, DisplayOrder = sourceBlock.Block.DisplayOrder };
                    connection.Insert(newBlock);
                    foreach (var sourceField in sourceBlock.Fields.OrderBy(item => item.DisplayOrder))
                    {
                        var newField = new FieldDefinition { Id = Guid.NewGuid(), LogicalId = sourceField.LogicalId, BlockDefinitionId = newBlock.Id, Label = sourceField.Label, FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder, IsRequired = sourceField.IsRequired, OptionsJson = sourceField.OptionsJson };
                        connection.Insert(newField);
                        var key = (sourceField.FieldType, Label: sourceField.Label.Trim().ToUpperInvariant());
                        string? valueJson = null;
                        if (!oldValuesByLogicalId.TryGetValue(sourceField.LogicalId, out valueJson) &&
                            uniqueSourceKeys.Contains(key))
                        {
                            oldValuesByLegacyKey.TryGetValue(key, out valueJson);
                        }
                        if (valueJson is null)
                        {
                            var legacyClient = connection.Find<ClientRow>(record.ExternalEntityId);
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
                if (oldTemplate.OwnerClientId is not null &&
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

    public async Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            }

            if (template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");

            if (connection.Table<EntityRecord>().Any(record => record.TemplateId == templateId))
            {
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche client et ne peut pas être supprimé.");
            }

            DeleteTemplateDefinitions(connection, templateId);
            connection.Delete(template);
        }, cancellationToken);
    }

    public async Task<BlockDefinition> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        if (template.Template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var block = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = template.Template.Id,
            Name = name.Trim(),
            DisplayOrder = 0
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>()
                .Where(item => item.TemplateId == template.Template.Id)
                .Count();
            connection.Insert(block);
            TouchTemplate(connection, template.Template.Id);
        }, cancellationToken);
        return block;
    }

    public async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<BlockTemplate>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(item => item.Name)
            .ToListAsync(), cancellationToken);
        var result = new List<BlockTemplateDefinition>(templates.Count);
        foreach (var template in templates)
        {
            var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
                .Where(field => field.BlockTemplateId == template.Id)
                .OrderBy(field => field.DisplayOrder)
                .ToListAsync(), cancellationToken);
            result.Add(new BlockTemplateDefinition { Template = template, Fields = fields });
        }

        return result;
    }

    public async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<BlockTemplate>(blockTemplateId), cancellationToken);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return null;
        var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
            .Where(field => field.BlockTemplateId == template.Id)
            .OrderBy(field => field.DisplayOrder)
            .ToListAsync(), cancellationToken);
        return new BlockTemplateDefinition { Template = template, Fields = fields };
    }

    public async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(
        string name,
        string blockName,
        IReadOnlyList<FieldDefinition> fields,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom du modèle de bloc est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName)) throw new ArgumentException("Le nom du bloc est requis.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);

        var now = DateTime.UtcNow;
        var template = new BlockTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            BlockName = blockName.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var sourceField in fields.OrderBy(field => field.DisplayOrder))
            {
                connection.Insert(new BlockTemplateField
                {
                    Id = Guid.NewGuid(),
                    BlockTemplateId = template.Id,
                    Label = sourceField.Label,
                    FieldType = sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    IsRequired = sourceField.IsRequired,
                    OptionsJson = sourceField.OptionsJson
                });
            }
        }, cancellationToken);

        return await GetBlockTemplateAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    }

    public async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(
        Guid templateId,
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        var target = await GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche cible est introuvable.");
        if (target.Template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var source = await GetBlockTemplateAsync(blockTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");

        var now = DateTime.UtcNow;
        var block = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = target.Template.Id,
            Name = source.Template.BlockName,
            DisplayOrder = 0
        };
        var createdFields = new List<FieldDefinition>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>()
                .Where(item => item.TemplateId == target.Template.Id)
                .Count();
            connection.Insert(block);
            foreach (var sourceField in source.Fields.OrderBy(field => field.DisplayOrder))
            {
                var field = new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = block.Id,
                    Label = sourceField.Label,
                    FieldType = sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    IsRequired = sourceField.IsRequired,
                    OptionsJson = sourceField.OptionsJson
                };
                connection.Insert(field);
                createdFields.Add(field);
            }
            TouchTemplate(connection, target.Template.Id);
        }, cancellationToken);

        return new BlockDefinitionModel { Block = block, Fields = createdFields };
    }

    public async Task<FieldDefinition> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        var block = await GetBlockInWorkspaceAsync(blockId, cancellationToken)
            ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
        var field = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            LogicalId = Guid.NewGuid(),
            BlockDefinitionId = block.Id,
            Label = label.Trim(),
            FieldType = fieldType,
            DisplayOrder = 0
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            field.DisplayOrder = connection.Table<FieldDefinition>()
                .Where(item => item.BlockDefinitionId == block.Id)
                .Count();
            connection.Insert(field);
            TouchTemplateForBlock(connection, block.Id);
        }, cancellationToken);
        return field;
    }

    public async Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = GetBlockInWorkspace(connection, block.Id, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            existing.Name = block.Name.Trim();
            existing.DisplayOrder = block.DisplayOrder;
            connection.Update(existing);
            TouchTemplateForBlock(connection, existing.Id);
        }, cancellationToken);
    }

    public async Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = GetFieldInWorkspace(connection, field.Id, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            existing.Label = field.Label.Trim();
            if (existing.FieldType != field.FieldType)
            {
                var values = connection.Table<FieldValue>()
                    .Where(value => value.FieldDefinitionId == existing.Id)
                    .ToList();
                foreach (var value in values)
                {
                    value.ValueJson = ConvertFieldValue(existing.FieldType, field.FieldType, value.ValueJson);
                    value.UpdatedAt = DateTime.UtcNow;
                    connection.Update(value);
                }
            }
            existing.FieldType = field.FieldType;
            existing.IsRequired = field.IsRequired;
            existing.OptionsJson = field.OptionsJson;
            existing.DisplayOrder = field.DisplayOrder;
            connection.Update(existing);
            TouchTemplateForField(connection, existing.Id);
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
                using var addressDocument = JsonDocument.Parse(json);
                if (addressDocument.RootElement.ValueKind != JsonValueKind.Object)
                    return string.Empty;
                var location = addressDocument.RootElement.EnumerateObject()
                    .FirstOrDefault(property => string.Equals(property.Name, "Location", StringComparison.OrdinalIgnoreCase));
                if (location.Value.ValueKind == JsonValueKind.Object)
                {
                    var point = JsonSerializer.Deserialize<GeoPointValue>(location.Value.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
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
                return point is null ? string.Empty : JsonSerializer.Serialize(new AddressValue { Location = point }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException) { return string.Empty; }
        }

        string text;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.String)
                text = root.GetString() ?? string.Empty;
            else if (root.ValueKind == JsonValueKind.Number)
                text = root.GetRawText();
            else if (root.ValueKind is JsonValueKind.True or JsonValueKind.False)
                text = root.GetBoolean() ? "true" : "false";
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
            else
                text = string.Empty;
        }
        catch (JsonException)
        {
            text = json;
        }

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return targetType switch
        {
            FieldType.ShortText or FieldType.LongText or FieldType.Number or FieldType.Email or FieldType.Url or FieldType.Dropdown =>
                JsonSerializer.Serialize(text, options),
            FieldType.Comment => JsonSerializer.Serialize(new CommentValue { Text = text }, options),
            FieldType.Phone => JsonSerializer.Serialize(new PhoneNumberValue { Number = text }, options),
            FieldType.Address => JsonSerializer.Serialize(new AddressValue { Address = text }, options),
            FieldType.GeoPoint => TryParseGeoPoint(text, out var point)
                ? JsonSerializer.Serialize(point, options)
                : string.Empty,
            FieldType.Document => JsonSerializer.Serialize(new DocumentValue
            {
                FilePath = text,
                FileName = Path.GetFileName(text)
            }, options),
            FieldType.Date => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                ? JsonSerializer.Serialize(date)
                : string.Empty,
            FieldType.Checkbox => JsonSerializer.Serialize(
                bool.TryParse(text, out var boolean) ? boolean :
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

    public async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = GetBlockInWorkspace(connection, blockId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            EnsureTemplateHasAtMostOneRecord(connection, block.TemplateId);
            DeleteFieldValuesForBlock(connection, block);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
            NormalizeBlockOrder(connection, block.TemplateId);
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    public async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = GetFieldInWorkspace(connection, fieldId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            var block = connection.Find<BlockDefinition>(field.BlockDefinitionId)!;
            EnsureTemplateHasAtMostOneRecord(connection, block.TemplateId);
            DeleteFieldValuesForField(connection, block.TemplateId, field.Id);
            connection.Delete(field);
            NormalizeFieldOrder(connection, field.BlockDefinitionId);
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    public async Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            }

            var blocks = connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == templateId)
                .OrderBy(block => block.DisplayOrder)
                .ToList();
            MoveItem<BlockDefinition>(blocks, block => block.Id == blockId, offset);
            for (var index = 0; index < blocks.Count; index++)
            {
                blocks[index].DisplayOrder = index;
                connection.Update(blocks[index]);
            }
            TouchTemplate(connection, templateId);
        }, cancellationToken);
    }

    public async Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = GetBlockInWorkspace(connection, blockId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            var fields = connection.Table<FieldDefinition>()
                .Where(field => field.BlockDefinitionId == block.Id)
                .OrderBy(field => field.DisplayOrder)
                .ToList();
            MoveItem<FieldDefinition>(fields, field => field.Id == fieldId, offset);
            for (var index = 0; index < fields.Count; index++)
            {
                fields[index].DisplayOrder = index;
                connection.Update(fields[index]);
            }
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    public async Task SaveFieldValueAsync(
        Guid recordId,
        Guid fieldDefinitionId,
        string valueJson,
        CancellationToken cancellationToken = default)
    {
        await SaveFieldValuesAsync(recordId, new Dictionary<Guid, string> { [fieldDefinitionId] = valueJson }, cancellationToken);
    }

    public async Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (values.Count == 0)
        {
            return;
        }

        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<EntityRecord>(recordId);
            if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");
            }

            foreach (var (fieldDefinitionId, valueJson) in values)
            {
                var field = connection.Find<FieldDefinition>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<BlockDefinition>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
                if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId || template.Id != record.TemplateId)
                {
                    throw new InvalidOperationException("La fiche ou le champ demandé n’existe pas dans cet espace de travail.");
                }

                var value = connection.Table<FieldValue>()
                    .Where(item => item.EntityRecordId == recordId && item.FieldDefinitionId == fieldDefinitionId)
                    .OrderByDescending(item => item.UpdatedAt)
                    .ThenBy(item => item.Id)
                    .FirstOrDefault();
                if (value is null)
                {
                    connection.Insert(new FieldValue
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson,
                        DateTime.UtcNow,
                        value.Id,
                        recordId,
                        fieldDefinitionId);
                    if (updated != 1)
                    {
                        throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                }
            }

            record.UpdatedAt = DateTime.UtcNow;
            connection.Update(record);
        }, cancellationToken);
    }

    public async Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        var now = DateTime.UtcNow;
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            TemplateId = template.Template.Id,
            EntityType = template.Template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var blocks = new List<BlockInstanceModel>(template.Blocks.Count);
        foreach (var blockDefinition in template.Blocks)
        {
            var block = new BlockInstance
            {
                Id = Guid.NewGuid(),
                EntityRecordId = record.Id,
                BlockDefinitionId = blockDefinition.Block.Id,
                Name = blockDefinition.Block.Name,
                DisplayOrder = blockDefinition.Block.DisplayOrder
            };
            blocks.Add(new BlockInstanceModel { Block = block, Values = [] });
        }

        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(record);
            foreach (var block in blocks)
            {
                connection.Insert(block.Block);
            }
        }, cancellationToken);

        return new EntityRecordModel { Record = record, Blocks = blocks };
    }

    public async Task<EntityRecordModel> GetOrCreateRecordAsync(
        Guid externalEntityId,
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var recordId = Guid.Empty;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Table<EntityRecord>()
                .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ExternalEntityId == externalEntityId)
                .OrderByDescending(item => item.UpdatedAt)
                .FirstOrDefault();
            if (existing is not null)
            {
                if (existing.TemplateId != templateId)
                {
                    throw new InvalidOperationException(
                        "Cette fiche possède déjà des données associées à un autre modèle. " +
                        "Le changement de modèle est bloqué tant qu'une migration qui conserve ces données n'est pas disponible.");
                }

                recordId = existing.Id;
                return;
            }

            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            }

            var now = DateTime.UtcNow;
            var record = new EntityRecord
            {
                Id = Guid.NewGuid(),
                WorkspaceId = _workspaceContext.WorkspaceId,
                TemplateId = templateId,
                ExternalEntityId = externalEntityId,
                EntityType = template.EntityType,
                CreatedAt = now,
                UpdatedAt = now
            };
            recordId = record.Id;
            connection.Insert(record);
            foreach (var definition in connection.Table<BlockDefinition>()
                         .Where(item => item.TemplateId == templateId)
                         .OrderBy(item => item.DisplayOrder)
                         .ToList())
            {
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = definition.Id,
                    Name = definition.Name,
                    DisplayOrder = definition.DisplayOrder
                });
            }
        }, cancellationToken);

        return await GetRecordAsync(recordId == Guid.Empty
                ? throw new InvalidOperationException("La création de la fiche a échoué.")
                : recordId,
                cancellationToken)
            ?? throw new InvalidOperationException("La fiche dynamique existante est inaccessible.");
    }

    // Aucune suppression ni écrasement : seules les instances absentes sont créées.
    private async Task EnsureBlockInstancesAsync(EntityRecord record)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var definitions = connection.Table<BlockDefinition>()
                .Where(definition => definition.TemplateId == record.TemplateId)
                .OrderBy(definition => definition.DisplayOrder)
                .ToList();
            var existingIds = connection.Table<BlockInstance>()
                .Where(block => block.EntityRecordId == record.Id)
                .ToList()
                .Select(block => block.BlockDefinitionId)
                .ToHashSet();
            foreach (var definition in definitions.Where(definition => !existingIds.Contains(definition.Id)))
            {
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = definition.Id,
                    Name = definition.Name,
                    DisplayOrder = definition.DisplayOrder
                });
            }
        });
    }

    public async Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var record = await _database.ReadAsync(connection => connection.FindAsync<EntityRecord>(recordId), cancellationToken);
        if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId)
        {
            return null;
        }

        await EnsureBlockInstancesAsync(record);
        return await _database.ReadAsync(async connection =>
        {
            var currentRecord = await connection.FindAsync<EntityRecord>(recordId);
            if (currentRecord is null || currentRecord.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                return null;
            }

            var allBlocks = await connection.Table<BlockInstance>()
                .Where(block => block.EntityRecordId == recordId)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();
            var definitions = await connection.Table<BlockDefinition>()
                .Where(definition => definition.TemplateId == currentRecord.TemplateId)
                .ToListAsync();
            var definitionIds = definitions.Select(definition => definition.Id).ToHashSet();
            var blocks = allBlocks
                .Where(block => definitionIds.Contains(block.BlockDefinitionId))
                .GroupBy(block => block.BlockDefinitionId)
                .Select(group => group.OrderBy(block => block.Id).First())
                .OrderBy(block => block.DisplayOrder)
                .ToList();
            var values = await connection.Table<FieldValue>()
                .Where(value => value.EntityRecordId == recordId)
                .ToListAsync();
            var models = new List<BlockInstanceModel>(blocks.Count);
            foreach (var block in blocks)
            {
                var fieldDefinitions = await connection.Table<FieldDefinition>()
                    .Where(field => field.BlockDefinitionId == block.BlockDefinitionId)
                    .ToListAsync();
                var fieldIds = fieldDefinitions.Select(field => field.Id).ToHashSet();
                models.Add(new BlockInstanceModel
                {
                    Block = block,
                    Values = values.Where(value => fieldIds.Contains(value.FieldDefinitionId)).ToList()
                });
            }

            return new EntityRecordModel { Record = currentRecord, Blocks = models };
        }, cancellationToken);
    }

    private async Task<BlockDefinition?> GetBlockInWorkspaceAsync(Guid blockId, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var block = await connection.FindAsync<BlockDefinition>(blockId);
            if (block is null)
            {
                return null;
            }

            var template = await connection.FindAsync<EntityTemplate>(block.TemplateId);
            return template?.WorkspaceId == _workspaceContext.WorkspaceId ? block : null;
        }, cancellationToken);
    }

    private async Task<FieldDefinition?> GetFieldInWorkspaceAsync(Guid fieldId, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var field = await connection.FindAsync<FieldDefinition>(fieldId);
            if (field is null)
            {
                return null;
            }

            var block = await connection.FindAsync<BlockDefinition>(field.BlockDefinitionId);
            var template = block is null ? null : await connection.FindAsync<EntityTemplate>(block.TemplateId);
            return template?.WorkspaceId == _workspaceContext.WorkspaceId ? field : null;
        }, cancellationToken);
    }

    private static void MoveItem<T>(IList<T> items, Func<T, bool> predicate, int offset)
    {
        var currentIndex = -1;
        for (var index = 0; index < items.Count; index++)
        {
            if (predicate(items[index]))
            {
                currentIndex = index;
                break;
            }
        }
        if (currentIndex < 0)
        {
            throw new InvalidOperationException("L’élément demandé n’existe pas.");
        }

        var targetIndex = Math.Clamp(currentIndex + offset, 0, items.Count - 1);
        if (currentIndex == targetIndex)
        {
            return;
        }

        var item = items[currentIndex];
        items.RemoveAt(currentIndex);
        items.Insert(targetIndex, item);
    }

    private async Task<TemplateDefinition> LoadTemplateAsync(EntityTemplate template, CancellationToken cancellationToken)
    {
        return await _database.ReadAsync(async connection =>
        {
            var current = await connection.FindAsync<EntityTemplate>(template.Id);
            if (current is null || current.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                return null;
            }

            var blocks = await connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == current.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();
            var fields = await connection.QueryAsync<FieldDefinition>(
                "SELECT f.* FROM FieldDefinitions f INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId WHERE b.TemplateId = ?",
                current.Id);
            var fieldsByBlock = fields
                .GroupBy(field => field.BlockDefinitionId)
                .ToDictionary(group => group.Key, group => group.OrderBy(field => field.DisplayOrder).ToList());
            var models = blocks.Select(block => new BlockDefinitionModel
            {
                Block = block,
                Fields = fieldsByBlock.GetValueOrDefault(block.Id) ?? []
            }).ToList();

            return new TemplateDefinition { Template = current, Blocks = models };
        }, cancellationToken) ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private async Task EnsureClientTableAsync(CancellationToken cancellationToken)
    {
        var exists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1,
            cancellationToken);
        if (exists)
        {
            var columns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"), cancellationToken);
            if (columns.All(column => column.Name != nameof(ClientRow.WorkspaceId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''"), cancellationToken);
            }
        }

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<ClientRow>(), cancellationToken);
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty), cancellationToken);
    }

    private async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        var recordsTableExists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'EntityRecords'") == 1);
        if (recordsTableExists)
        {
            var existingRecordColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityRecords"));
            if (existingRecordColumns.All(column => column.Name != nameof(EntityRecord.ExternalEntityId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE EntityRecords ADD COLUMN ExternalEntityId TEXT NOT NULL DEFAULT ''"));
            }
        }

        await _database.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<EntityTemplate>();
            await connection.CreateTableAsync<BlockDefinition>();
            await connection.CreateTableAsync<FieldDefinition>();
            await connection.CreateTableAsync<EntityRecord>();
            await connection.CreateTableAsync<BlockInstance>();
            await connection.CreateTableAsync<FieldValue>();
            await connection.CreateTableAsync<BlockTemplate>();
            await connection.CreateTableAsync<BlockTemplateField>();
        });

        var fieldColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("FieldDefinitions"));
        if (fieldColumns.All(column => column.Name != nameof(FieldDefinition.LogicalId)))
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE FieldDefinitions ADD COLUMN LogicalId TEXT NOT NULL DEFAULT ''"));
        }

        // Existing fields receive their immutable database identity once. Future clones
        // explicitly carry this value forward, even when their labels are blank or renamed.
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE FieldDefinitions SET LogicalId = Id WHERE LogicalId IS NULL OR LogicalId = ''"));

        var templateColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityTemplates"));
        if (templateColumns.All(column => column.Name != nameof(EntityTemplate.OwnerClientId)))
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN OwnerClientId TEXT NULL"));
        }

        var reusableColumnAdded = templateColumns.All(column => column.Name != nameof(EntityTemplate.IsReusable));
        var systemColumnAdded = templateColumns.All(column => column.Name != nameof(EntityTemplate.IsSystem));
        if (reusableColumnAdded)
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsReusable INTEGER NOT NULL DEFAULT 1"));
        }

        if (systemColumnAdded)
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsSystem INTEGER NOT NULL DEFAULT 0"));
        }

        await _database.ExecuteTransactionAsync(connection =>
        {
            if (reusableColumnAdded)
            {
                foreach (var template in connection.Table<EntityTemplate>().ToList())
                {
                    if (template.OwnerClientId is not null ||
                        template.Name == "Fiche client")
                    {
                        template.IsReusable = false;
                        connection.Update(template);
                    }
                }
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.ExternalEntityId != Guid.Empty)
                .ToList();
            foreach (var record in records)
            {
                var template = connection.Find<EntityTemplate>(record.TemplateId);
                if (template is null || template.WorkspaceId != record.WorkspaceId || template.OwnerClientId is not null ||
                    template.Name != $"Fiche de {record.ExternalEntityId:N}")
                {
                    continue;
                }

                template.OwnerClientId = record.ExternalEntityId;
                template.IsReusable = false;
                connection.Update(template);
            }
        });

        await EnsureBuiltInContactTemplateAsync();
        await EnsurePrivateContactTemplatesHaveMeetingsAsync();
    }

    private async Task EnsureBuiltInContactTemplateAsync()
    {
        var existing = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId && template.IsSystem).FirstOrDefaultAsync());
        if (existing is not null)
        {
            await EnsureMeetingsObjectAsync(existing.Id);
            return;
        }

        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId,
            Name = "Contact téléphone", EntityType = "Client", IsReusable = true, IsSystem = true,
            CreatedAt = now, UpdatedAt = now
        };
        var contactBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Coordonnées", DisplayOrder = 0 };
        var notesBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Notes", DisplayOrder = 1 };
        var meetingsBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Rendez-vous", DisplayOrder = 2 };
        await _database.ExecuteTransactionAsync(connection =>
        {
            if (connection.Table<EntityTemplate>().Any(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.IsSystem)) return;
            connection.Insert(template);
            connection.Insert(contactBlock);
            connection.Insert(notesBlock);
            connection.Insert(meetingsBlock);
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Adresse", FieldType = FieldType.Address, DisplayOrder = 0 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Téléphone", FieldType = FieldType.Phone, DisplayOrder = 1 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Email", FieldType = FieldType.Email, DisplayOrder = 2 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = notesBlock.Id, Label = "Commentaire", FieldType = FieldType.Comment, DisplayOrder = 0 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = meetingsBlock.Id, Label = "Agenda", FieldType = FieldType.Meetings, DisplayOrder = 0 });
        });
    }

    private async Task EnsurePrivateContactTemplatesHaveMeetingsAsync()
    {
        var templateIds = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                               (template.OwnerClientId != null || !template.IsReusable) && template.EntityType == "Client")
            .ToListAsync());
        foreach (var template in templateIds)
            await EnsureMeetingsObjectAsync(template.Id);
    }

    private async Task EnsureMeetingsObjectAsync(Guid templateId)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return;

            var blocks = connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == templateId).ToList();
            var meetingsBlock = blocks.FirstOrDefault(block =>
                string.Equals(block.Name, "Rendez-vous", StringComparison.OrdinalIgnoreCase));
            if (meetingsBlock is null)
            {
                meetingsBlock = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = templateId,
                    Name = "Rendez-vous",
                    DisplayOrder = blocks.Count == 0 ? 0 : blocks.Max(block => block.DisplayOrder) + 1
                };
                connection.Insert(meetingsBlock);
            }

            var fields = connection.Table<FieldDefinition>()
                .Where(field => field.BlockDefinitionId == meetingsBlock.Id).ToList();
            if (!fields.Any(field => field.FieldType == FieldType.Meetings))
            {
                connection.Insert(new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = meetingsBlock.Id,
                    Label = "Agenda",
                    FieldType = FieldType.Meetings,
                    DisplayOrder = fields.Count == 0 ? 0 : fields.Max(field => field.DisplayOrder) + 1
                });
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId && record.TemplateId == templateId)
                .ToList();
            foreach (var record in records)
            {
                var hasInstance = connection.Table<BlockInstance>()
                    .Any(instance => instance.EntityRecordId == record.Id && instance.BlockDefinitionId == meetingsBlock.Id);
                if (!hasInstance)
                {
                    connection.Insert(new BlockInstance
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = meetingsBlock.Id,
                        Name = meetingsBlock.Name,
                        DisplayOrder = meetingsBlock.DisplayOrder
                    });
                }
            }
        });
    }

    private static BlockDefinition? GetBlockInWorkspace(
        SQLiteConnection connection,
        Guid blockId,
        Guid workspaceId)
    {
        var block = connection.Find<BlockDefinition>(blockId);
        var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
        return template?.WorkspaceId == workspaceId && template.IsSystem == false ? block : null;
    }

    private static FieldDefinition? GetFieldInWorkspace(
        SQLiteConnection connection,
        Guid fieldId,
        Guid workspaceId)
    {
        var field = connection.Find<FieldDefinition>(fieldId);
        return field is not null && GetBlockInWorkspace(connection, field.BlockDefinitionId, workspaceId) is not null
            ? field
            : null;
    }

    private void TouchTemplate(SQLiteConnection connection, Guid templateId)
    {
        var template = connection.Find<EntityTemplate>(templateId);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
        {
            return;
        }

        template.UpdatedAt = DateTime.UtcNow;
        connection.Update(template);
    }

    private void TouchTemplateForBlock(SQLiteConnection connection, Guid blockId)
    {
        var block = connection.Find<BlockDefinition>(blockId);
        if (block is not null)
        {
            TouchTemplate(connection, block.TemplateId);
        }
    }

    private void TouchTemplateForField(SQLiteConnection connection, Guid fieldId)
    {
        var field = connection.Find<FieldDefinition>(fieldId);
        if (field is not null)
        {
            TouchTemplateForBlock(connection, field.BlockDefinitionId);
        }
    }

    private void EnsureTemplateHasAtMostOneRecord(SQLiteConnection connection, Guid templateId)
    {
        var records = connection.Table<EntityRecord>()
            .Where(record => record.TemplateId == templateId)
            .ToList();
        if (records.Count > 1 || records.Any(record => record.WorkspaceId != _workspaceContext.WorkspaceId))
        {
            throw new InvalidOperationException(
                "La structure est utilisée par plusieurs fiches. Clonez le template avant de supprimer des blocs ou champs.");
        }
    }

    private static void DeleteFieldValuesForBlock(SQLiteConnection connection, BlockDefinition block)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
            "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
            block.TemplateId,
            block.Id);
    }

    private static void DeleteFieldValuesForField(SQLiteConnection connection, Guid templateId, Guid fieldId)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE FieldDefinitionId = ? " +
            "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?)",
            fieldId,
            templateId);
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

    private static void NormalizeBlockOrder(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .OrderBy(block => block.DisplayOrder)
            .ToList();
        for (var index = 0; index < blocks.Count; index++)
        {
            blocks[index].DisplayOrder = index;
            connection.Update(blocks[index]);
        }
    }

    private static void NormalizeFieldOrder(SQLiteConnection connection, Guid blockId)
    {
        var fields = connection.Table<FieldDefinition>()
            .Where(field => field.BlockDefinitionId == blockId)
            .OrderBy(field => field.DisplayOrder)
            .ToList();
        for (var index = 0; index < fields.Count; index++)
        {
            fields[index].DisplayOrder = index;
            connection.Update(fields[index]);
        }
    }
}
