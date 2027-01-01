using UltimateManager.Models.DynamicForms;
using UltimateManager.Models;
using UltimateManager.Services;

internal sealed class DynamicFormServiceStub : IClientTemplateCatalogManagementService, IClientDynamicFormEditingService, IClientDynamicRecordEditingService, IClientTemplateAssignmentService
{
    public List<TemplateDefinition> TemplateDefinitions { get; } = [];
    public List<EntityTemplate> PersistedTemplates { get; } = [];
    public List<EntityRecord> PersistedRecords { get; } = [];
    public int PersistenceWrites { get; private set; }
    public int GetOrCreateCalls { get; private set; }
    public Guid ActualTemplateId { get; set; } = Guid.NewGuid();
    public Guid LastLoadedTemplateId { get; private set; }
    public EntityRecordModel? ExistingRecord { get; set; }
    public Guid? LastSavedRecordId { get; private set; }
    public IReadOnlyDictionary<Guid, string>? LastSavedFieldValues { get; private set; }
    public Func<Guid, CancellationToken, Task<TemplateDefinition?>>? TemplateResolver { get; set; }

    public Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<TemplateDefinition>>(TemplateDefinitions);

    public Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        TemplateResolver is not null
            ? TemplateResolver(templateId, cancellationToken)
            : Task.FromResult<TemplateDefinition?>(TemplateDefinitions.FirstOrDefault(template => template.Template.Id == templateId)
                ?? new TemplateDefinition { Template = new EntityTemplate { Id = templateId, Name = "Persisté", EntityType = "Client" } });

    public Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ExistingRecord);

    public Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, string entityType, CancellationToken cancellationToken = default) =>
        Task.FromResult(ExistingRecord?.Record.EntityType == entityType ? ExistingRecord : null);

    public Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task<TemplateDefinition> EnsureClientTemplateAsync(Guid externalEntityId, Guid sourceTemplateId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task<EntityRecordModel> CreateClientWithDraftAsync(
        UltimateManager.Models.Client client,
        TemplateDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        PersistenceWrites++;
        PersistedTemplates.Add(draft.Template);
        var templateId = ActualTemplateId;
        var record = new EntityRecord { Id = Guid.NewGuid(), TemplateId = templateId, ExternalEntityId = client.Id };
        PersistedRecords.Add(record);
        return Task.FromResult(new EntityRecordModel { Record = record });
    }

    public Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default)
    {
        GetOrCreateCalls++;
        LastLoadedTemplateId = templateId;
        return Task.FromResult(new EntityRecordModel { Record = new EntityRecord { Id = Guid.NewGuid(), TemplateId = templateId, ExternalEntityId = externalEntityId } });
    }

    public Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Client", CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task<TemplateDefinition> EnsureDefaultClientTemplateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task<TemplateDefinition> GetDefaultClientTemplateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new TemplateDefinition());

    public Task SetDefaultTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, []));
    public Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview(clientIds.Count, clientIds.Count, 0, 0, 0, 0, 0, 0, 0, 0, []));
    public Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult(0);
    public Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) => Task.FromResult(clientIds.Count);

    public Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BlockDefinition());

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BlockTemplateDefinition>>([]);
    public Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        Task.FromResult<BlockTemplateDefinition?>(null);
    public Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BlockTemplateDefinition());
    public Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new BlockDefinitionModel { Block = new BlockDefinition(), Fields = [] });

    public Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        Task.FromResult(new FieldDefinition());
    public Task<FieldDefinition> AddStandaloneFieldAsync(Guid templateId, Guid pageId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        Task.FromResult(new FieldDefinition { Label = label, FieldType = fieldType });
    public Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    public Task ReplaceStructureAsync(
        Guid templateId,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateBlock> blocks,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateField> standaloneFields,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default)
    {
        if (FailStructureWrite) throw new InvalidOperationException("injected");
        StructureWrites++;
        return Task.CompletedTask;
    }

    public bool FailStructureWrite { get; set; }
    public int StructureWrites { get; private set; }

    public Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task SaveFieldValueAsync(Guid recordId, Guid fieldDefinitionId, string valueJson, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default)
    {
        LastSavedRecordId = recordId;
        LastSavedFieldValues = values.ToDictionary(item => item.Key, item => item.Value);
        return Task.CompletedTask;
    }
    public Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default) => Task.FromResult(new EntityRecordModel());
    public Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default) => Task.FromResult<EntityRecordModel?>(null);
}

internal sealed class ClientServiceStub : IClientService
{
    public Client? ExistingClient { get; set; }
    public Client? UpdatedClient { get; private set; }
    public Func<Guid, CancellationToken, Task<Client?>>? ClientResolver { get; set; }

    public Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Client>>([]);
    public Task<IReadOnlyList<Client>> GetDirectoryAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Client>>([]);
    public Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        ClientResolver is not null
            ? ClientResolver(id, cancellationToken)
            : Task.FromResult(ExistingClient?.Id == id ? ExistingClient : null);
    public Task<IReadOnlyList<Client>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Client>>(
            ExistingClient is not null && ids.Contains(ExistingClient.Id) ? [ExistingClient] : []);
    public Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default) => Task.FromResult(client);
    public Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        UpdatedClient = client;
        return Task.FromResult(client);
    }
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Client>>([]);
}

internal sealed class MapProviderStub : IMapProvider
{
    public LocationResult? Result { get; set; }
    public LocationResult? InitialLocation { get; private set; }

    public Task<LocationResult?> PickAsync(LocationResult? initialLocation = null, CancellationToken cancellationToken = default)
    {
        InitialLocation = initialLocation;
        return Task.FromResult(Result);
    }
}

internal sealed class AutomaticBackupStub : IAutomaticBackupService
{
    public int SaveAfterChangeCount { get; private set; }

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SaveAfterChangeCount++;
        return Task.CompletedTask;
    }
}


internal sealed class AgendaHistoryPreviewStub : IAgendaHistoryPreviewService
{
    public Task<AgendaHistoryPreviewResult> GetPreviewAsync(
        Guid contactId,
        bool isExpanded = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new AgendaHistoryPreviewResult([], 0, 3));
}


internal sealed class NoopClientDetailsPersistenceService : IClientDetailsPersistenceService
{
    public int SaveCallCount { get; private set; }

    public Task SaveAsync(
        Client client,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        SaveCallCount++;
        return Task.CompletedTask;
    }
}
