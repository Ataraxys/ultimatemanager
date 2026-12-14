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
    private readonly UltimateManager.Application.Abstractions.IContactDynamicFormRepository _contactDynamicForms;
    private readonly UltimateManager.Application.Abstractions.IContactDraftRepository _contactDrafts;
    private readonly SqliteClientTemplateDistributionService _templateDistribution;

    public SqliteClientDynamicFormOperations(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, Task> ensureMeetingsObject,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        Func<Guid, CancellationToken, Task<EntityRecordModel?>> getRecord,
        UltimateManager.Application.Abstractions.IContactDynamicFormRepository contactDynamicForms,
        UltimateManager.Application.Abstractions.IContactDraftRepository contactDrafts,
        UltimateManager.Application.Abstractions.IContactTemplateRepository contactTemplates,
        UltimateManager.Application.Abstractions.IContactTemplateDistributionRepository templateDistribution)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _ensureClientTable = ensureClientTable;
        _ensureMeetingsObject = ensureMeetingsObject;
        _getTemplate = getTemplate;
        _getRecord = getRecord;
        _contactDynamicForms = contactDynamicForms ?? throw new ArgumentNullException(nameof(contactDynamicForms));
        _contactDrafts = contactDrafts ?? throw new ArgumentNullException(nameof(contactDrafts));
        _templateDistribution = new SqliteClientTemplateDistributionService(
            workspaceContext, ensureInitialized, ensureClientTable, getTemplate, contactTemplates, templateDistribution);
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
            await _contactDynamicForms.EnsureRecordTemplateExistsAsync(existingRecord.Id, cancellationToken);
            await _ensureMeetingsObject(existingRecord.TemplateId);
            return await _getTemplate(existingRecord.TemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template de la fiche client n’a pas pu être restauré.");
        }

        return await _getTemplate(clientTemplate.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template de la fiche client est introuvable.");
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

        var snapshot = new UltimateManager.Application.Abstractions.ContactDraftDefinition(
            draft.Template.EntityType,
            draft.Blocks.Select(block => new UltimateManager.Application.Abstractions.ContactDraftBlock(
                block.Block.Name,
                block.Block.DisplayOrder,
                block.Fields.Select(field => new UltimateManager.Application.Abstractions.ContactDraftField(
                    field.Id, field.Label, (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                    field.DisplayOrder, field.OptionsJson)).ToList())).ToList());

        var now = DateTime.UtcNow;
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        client.CreatedAt = client.CreatedAt == default ? now : client.CreatedAt;
        client.UpdatedAt = now;
        var contact = SqliteClientRepository.Map(client);
        var recordId = await _contactDrafts.CreateAsync(contact, snapshot, fieldValues, cancellationToken);
        return await _getRecord(recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable.");
    }


internal Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default) =>
        _templateDistribution.SaveClientTemplateAsync(clientTemplateId, name, cancellationToken);

    internal Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _templateDistribution.ApplyTemplateToAllClientsAsync(templateId, cancellationToken);

    internal Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        _templateDistribution.ApplyTemplateToClientsAsync(templateId, clientIds, cancellationToken);


}
