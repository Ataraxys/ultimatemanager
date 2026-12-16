using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Creates or repairs a client's private dynamic template and its associated record.
/// The operation preserves the existing record identity and its data when repairing legacy rows.
/// </summary>
internal sealed class SqliteClientTemplateService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitializedAsync;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplateAsync;
    private readonly Func<Guid, Task> _ensureMeetingsObjectAsync;

    internal SqliteClientTemplateService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitializedAsync,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplateAsync,
        Func<Guid, Task> ensureMeetingsObjectAsync)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitializedAsync = ensureInitializedAsync;
        _getTemplateAsync = getTemplateAsync;
        _ensureMeetingsObjectAsync = ensureMeetingsObjectAsync;
    }

internal async Task<TemplateDefinition> EnsureClientTemplateAsync(
        Guid externalEntityId,
        Guid sourceTemplateId,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitializedAsync(cancellationToken);
        TemplateDefinition? source;
        if (sourceTemplateId == Guid.Empty)
        {
            var defaultTemplate = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId && template.IsSystem)
                .FirstOrDefaultAsync(), cancellationToken);
            source = defaultTemplate is null
                ? null
                : await _getTemplateAsync(defaultTemplate.Id, cancellationToken);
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
            await _ensureMeetingsObjectAsync(existingRecord.TemplateId);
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
}
