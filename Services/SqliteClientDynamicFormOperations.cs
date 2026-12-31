using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.UseCases;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI adapter: maps legacy Client/template models to Application
/// contracts and delegates Contact-specific workflows to Application use cases.
/// </summary>
public sealed class SqliteClientDynamicFormOperations
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<CancellationToken, Task> _ensureClientTable;
    private readonly Func<Guid, Task> _ensureMeetingsObject;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;
    private readonly Func<CancellationToken, Task<IReadOnlyList<TemplateDefinition>>> _getTemplates;
    private readonly Func<Guid, CancellationToken, Task<EntityRecordModel?>> _getRecord;
    private readonly CreateContactWithDraft _createContactWithDraft;
    private readonly EnsurePrivateContactTemplate _ensurePrivateTemplate;
    private readonly SaveReusableContactTemplate _saveReusableTemplate;
    private readonly ApplyReusableContactTemplate _applyReusableTemplate;

    public SqliteClientDynamicFormOperations(
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, Task> ensureMeetingsObject,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        Func<CancellationToken, Task<IReadOnlyList<TemplateDefinition>>> getTemplates,
        Func<Guid, CancellationToken, Task<EntityRecordModel?>> getRecord,
        CreateContactWithDraft createContactWithDraft,
        EnsurePrivateContactTemplate ensurePrivateTemplate,
        SaveReusableContactTemplate saveReusableTemplate,
        ApplyReusableContactTemplate applyReusableTemplate)
    {
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
        _ensureClientTable = ensureClientTable ?? throw new ArgumentNullException(nameof(ensureClientTable));
        _ensureMeetingsObject = ensureMeetingsObject ?? throw new ArgumentNullException(nameof(ensureMeetingsObject));
        _getTemplate = getTemplate ?? throw new ArgumentNullException(nameof(getTemplate));
        _getTemplates = getTemplates ?? throw new ArgumentNullException(nameof(getTemplates));
        _getRecord = getRecord ?? throw new ArgumentNullException(nameof(getRecord));
        _createContactWithDraft = createContactWithDraft ?? throw new ArgumentNullException(nameof(createContactWithDraft));
        _ensurePrivateTemplate = ensurePrivateTemplate ?? throw new ArgumentNullException(nameof(ensurePrivateTemplate));
        _saveReusableTemplate = saveReusableTemplate ?? throw new ArgumentNullException(nameof(saveReusableTemplate));
        _applyReusableTemplate = applyReusableTemplate ?? throw new ArgumentNullException(nameof(applyReusableTemplate));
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
            var templates = await _getTemplates(cancellationToken);
            source = templates.FirstOrDefault(template => template.Template.IsSystem);
        }
        else
        {
            source = await _getTemplate(sourceTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le template source est introuvable dans cet espace de travail ou appartient à un autre espace de travail.");
        }

        var snapshot = source is null ? null : new UltimateManager.Application.Abstractions.ReusableContactTemplateDefinition(
            source.Template.EntityType,
            source.Blocks.Select(block => new UltimateManager.Application.Abstractions.ReusableContactTemplateBlock(
                block.Block.Id,
                block.Block.Name,
                block.Block.DisplayOrder,
                block.Fields.Select(field => new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                    field.Id,
                    field.Label,
                    (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                    field.DisplayOrder,
                    field.OptionsJson,
                    field.SourceFieldDefinitionId ?? field.Id)).ToList())).ToList(),
            source.StandaloneFields.Select(field => new UltimateManager.Application.Abstractions.ReusableContactTemplateField(
                field.Id,
                field.Label,
                (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                field.DisplayOrder,
                field.OptionsJson,
                field.SourceFieldDefinitionId ?? field.Id)).ToList(),
            source.Pages.ToList());

        var result = await _ensurePrivateTemplate.ExecuteAsync(
            _workspaceContext.WorkspaceId,
            externalEntityId,
            source?.Template.Id ?? Guid.Empty,
            snapshot,
            cancellationToken);

        if (!result.WasCreated)
            await _ensureMeetingsObject(result.TemplateId);

        return await _getTemplate(result.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException(result.WasCreated
                ? "Le template de la fiche client est introuvable."
                : "Le template de la fiche client n’a pas pu être restauré.");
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
                block.Block.Id,
                block.Block.Name,
                block.Block.DisplayOrder,
                block.Fields.Select(field => new UltimateManager.Application.Abstractions.ContactDraftField(
                    field.Id, field.Label, (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                    field.DisplayOrder, field.OptionsJson, field.SourceFieldDefinitionId ?? field.Id)).ToList())).ToList(),
            draft.StandaloneFields.Select(field => new UltimateManager.Application.Abstractions.ContactDraftField(
                field.Id, field.Label, (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                field.DisplayOrder, field.OptionsJson, field.SourceFieldDefinitionId ?? field.Id)).ToList(),
            draft.Pages.ToList());

        var now = DateTime.UtcNow;
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        client.CreatedAt = client.CreatedAt == default ? now : client.CreatedAt;
        client.UpdatedAt = now;
        var contact = ClientContactMapper.Map(client);
        var recordId = await _createContactWithDraft.ExecuteAsync(contact, snapshot, fieldValues, cancellationToken);
        var createdRecord = await _getRecord(recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable.");
        var draftContainsAgenda = draft.Blocks.SelectMany(block => block.Fields)
            .Concat(draft.StandaloneFields ?? [])
            .Any(field => field.FieldType == FieldType.Meetings);
        if (!draftContainsAgenda)
            return createdRecord;

        await _ensureMeetingsObject(createdRecord.Record.TemplateId);
        return await _getRecord(recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable après initialisation de ses objets intégrés.");
    }

    public Task EnsureBuiltInObjectsAsync(Guid templateId)
    {
        if (templateId == Guid.Empty)
            throw new ArgumentException("Un modèle de fiche est requis.", nameof(templateId));
        return _ensureMeetingsObject(templateId);
    }

    internal async Task<TemplateDefinition> SaveClientTemplateAsync(
        Guid clientTemplateId, string name, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var reusableId = await _saveReusableTemplate.ExecuteAsync(
            _workspaceContext.WorkspaceId, clientTemplateId, name, cancellationToken);
        return await _getTemplate(reusableId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sauvegardé est introuvable.");
    }

    internal async Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToAllClientsAsync(
        Guid templateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        return await _applyReusableTemplate.PreviewAsync(
            _workspaceContext.WorkspaceId, templateId, null, cancellationToken);
    }

    internal async Task<UltimateManager.Application.Abstractions.ContactTemplatePropagationPreview> PreviewTemplateToClientsAsync(
        Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clientIds);
        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        return await _applyReusableTemplate.PreviewAsync(
            _workspaceContext.WorkspaceId, templateId, clientIds, cancellationToken);
    }

    internal async Task<int> ApplyTemplateToAllClientsAsync(
        Guid templateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        return await _applyReusableTemplate.ExecuteAsync(
            _workspaceContext.WorkspaceId, templateId, null, cancellationToken);
    }

    internal async Task<int> ApplyTemplateToClientsAsync(
        Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clientIds);
        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        return await _applyReusableTemplate.ExecuteAsync(
            _workspaceContext.WorkspaceId, templateId, clientIds, cancellationToken);
    }
}