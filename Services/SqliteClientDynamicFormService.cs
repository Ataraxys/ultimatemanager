using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.UseCases;

namespace UltimateManager.Services;

/// <summary>
/// Contacts-facing facade. Generic dynamic-form behavior is delegated to the
/// generic engine; only client-specific orchestration lives in this service.
/// </summary>
public sealed class SqliteClientDynamicFormService :
    IClientDynamicRecordEditingService, IClientDynamicFormCreationService, IClientDynamicFormQueryService, IClientDynamicFormEditingService, IClientTemplateCatalogManagementService, IClientTemplateAssignmentService, IDynamicFormTemplateEditorService, IAsyncDisposable
{
    private readonly SqliteDynamicFormService _generic;
    private readonly SqliteClientDynamicFormInitializer _clientInitializer;
    private readonly SqliteClientDynamicFormOperations _operations;

    public SqliteClientDynamicFormService(
        SqliteDynamicFormService generic,
        IWorkspaceContext workspaceContext,
        IContactDynamicFormBootstrapper bootstrapper,
        CreateContactWithDraft createContactWithDraft,
        EnsurePrivateContactTemplate ensurePrivateTemplate,
        SaveReusableContactTemplate saveReusableTemplate,
        ApplyReusableContactTemplate applyReusableTemplate)
    {
        _generic = generic ?? throw new ArgumentNullException(nameof(generic));
        _clientInitializer = new SqliteClientDynamicFormInitializer(
            bootstrapper, generic.EnsureInitializedAsync);
        _operations = new SqliteClientDynamicFormOperations(
            workspaceContext,
            _clientInitializer.EnsureInitializedAsync,
            _clientInitializer.EnsureClientTableAsync,
            _clientInitializer.EnsureMeetingsObjectAsync,
            generic.GetTemplateAsync,
            generic.GetTemplatesAsync,
            generic.GetRecordAsync,
            createContactWithDraft,
            ensurePrivateTemplate,
            saveReusableTemplate,
            applyReusableTemplate);
    }

    // Compatibility constructor retained for the regression harness and existing callers.
    public SqliteClientDynamicFormService(
        SqliteDynamicFormService generic,
        IWorkspaceContext workspaceContext,
        IContactDynamicFormBootstrapper bootstrapper,
        IContactDynamicFormRepository contactDynamicForms,
        CreateContactWithDraft createContactWithDraft,
        IContactTemplateProvisioningRepository contactTemplateProvisioning,
        SaveReusableContactTemplate saveReusableTemplate,
        ApplyReusableContactTemplate applyReusableTemplate)
        : this(
            generic,
            workspaceContext,
            bootstrapper,
            createContactWithDraft,
            new EnsurePrivateContactTemplate(workspaceContext, contactTemplateProvisioning, contactDynamicForms),
            saveReusableTemplate,
            applyReusableTemplate)
    {
    }

    public ValueTask DisposeAsync() => _generic.DisposeAsync();

    public async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await _clientInitializer.EnsureInitializedAsync(cancellationToken);
        return await _generic.GetTemplatesAsync(cancellationToken);
    }

    public async Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _clientInitializer.EnsureInitializedAsync(cancellationToken);
        return await _generic.GetTemplateAsync(templateId, cancellationToken);
    }

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default)
    {
        await _clientInitializer.EnsureInitializedAsync(cancellationToken);
        return await _generic.GetRecordForExternalEntityAsync(externalEntityId, "Client", cancellationToken);
    }

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(
        Guid externalEntityId, string entityType, CancellationToken cancellationToken = default)
    {
        await _clientInitializer.EnsureInitializedAsync(cancellationToken);
        return await _generic.GetRecordForExternalEntityAsync(externalEntityId, entityType, cancellationToken);
    }

    public Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default) =>
        _generic.CloneTemplateAsync(sourceTemplateId, name, cancellationToken);

    public async Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Client", CancellationToken cancellationToken = default)
    {
        await _clientInitializer.EnsureInitializedAsync(cancellationToken);
        return await _generic.CreateTemplateAsync(name, entityType, cancellationToken);
    }

    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _generic.DeleteTemplateAsync(templateId, cancellationToken);

    public Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) =>
        _generic.AddBlockAsync(templateId, name, cancellationToken);
    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        _generic.GetBlockTemplatesAsync(cancellationToken);

    public Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        _generic.GetBlockTemplateAsync(blockTemplateId, cancellationToken);

    public Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default) =>
        _generic.SaveBlockTemplateAsync(name, blockName, fields, cancellationToken);

    public Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        _generic.AddBlockFromTemplateAsync(templateId, blockTemplateId, cancellationToken);

    public Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        _generic.AddFieldAsync(blockId, label, fieldType, cancellationToken);

    public Task<FieldDefinition> AddStandaloneFieldAsync(Guid templateId, Guid pageId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        _generic.AddStandaloneFieldAsync(templateId, pageId, label, fieldType, cancellationToken);

    public Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default) =>
        _generic.UpdatePageLayoutAsync(templateId, pages, cancellationToken);

    public Task ReplaceStructureAsync(
        Guid templateId,
        IReadOnlyList<DynamicFormTemplateBlock> blocks,
        IReadOnlyList<DynamicFormTemplateField> standaloneFields,
        IReadOnlyList<DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default) =>
        _generic.ReplaceStructureAsync(templateId, blocks, standaloneFields, pages, cancellationToken);

    public Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default) =>
        _generic.UpdateBlockAsync(block, cancellationToken);

    public Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default) =>
        _generic.UpdateFieldAsync(field, cancellationToken);

    public Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default) =>
        _generic.DeleteBlockAsync(blockId, cancellationToken);

    public Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default) =>
        _generic.DeleteFieldAsync(fieldId, cancellationToken);

    public Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default) =>
        _generic.MoveBlockAsync(templateId, blockId, offset, cancellationToken);

    public Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default) =>
        _generic.MoveFieldAsync(blockId, fieldId, offset, cancellationToken);

    public Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) =>
        _generic.MoveFieldToIndexAsync(blockId, fieldId, targetIndex, cancellationToken);

    public Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) =>
        _generic.MoveFieldToBlockAsync(sourceBlockId, targetBlockId, fieldId, targetIndex, cancellationToken);

    public Task SaveFieldValueAsync(Guid recordId, Guid fieldDefinitionId, string valueJson, CancellationToken cancellationToken = default) =>
        _generic.SaveFieldValueAsync(recordId, fieldDefinitionId, valueJson, cancellationToken);

    public Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default) =>
        _generic.SaveFieldValuesAsync(recordId, values, cancellationToken);

    public Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _generic.CreateRecordAsync(templateId, cancellationToken);

    public Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default) =>
        _generic.GetOrCreateRecordAsync(externalEntityId, templateId, cancellationToken);

    public Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default) =>
        _generic.GetRecordAsync(recordId, cancellationToken);

    public Task<TemplateDefinition> EnsureClientTemplateAsync(Guid externalEntityId, Guid sourceTemplateId, CancellationToken cancellationToken = default) =>
        _operations.EnsureClientTemplateAsync(externalEntityId, sourceTemplateId, cancellationToken);

    public Task<EntityRecordModel> CreateClientWithDraftAsync(Client client, TemplateDefinition draft, IReadOnlyDictionary<Guid, string> fieldValues, CancellationToken cancellationToken = default) =>
        _operations.CreateClientWithDraftAsync(client, draft, fieldValues, cancellationToken);

    public Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default) =>
        _operations.SaveClientTemplateAsync(clientTemplateId, name, cancellationToken);

    public Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToAllClientsAsync(
        Guid templateId, CancellationToken cancellationToken = default) =>
        _operations.PreviewTemplateToAllClientsAsync(templateId, cancellationToken);

    public Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToClientsAsync(
        Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        _operations.PreviewTemplateToClientsAsync(templateId, clientIds, cancellationToken);

    public Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _operations.ApplyTemplateToAllClientsAsync(templateId, cancellationToken);

    public Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        _operations.ApplyTemplateToClientsAsync(templateId, clientIds, cancellationToken);
}