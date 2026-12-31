using UltimateManager.Application.Abstractions;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Validates, previews and applies reusable Contact templates to all or selected Contacts.
/// </summary>
public sealed class ApplyReusableContactTemplate
{
    private readonly IDynamicFormTemplateCatalog _catalog;
    private readonly IContactTemplateDistributionRepository _repository;

    public ApplyReusableContactTemplate(
        IDynamicFormTemplateCatalog catalog,
        IContactTemplateDistributionRepository repository)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<ContactTemplatePropagationPreview> PreviewAsync(
        Guid workspaceId,
        Guid reusableTemplateId,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default)
    {
        var (source, definition) = await LoadDefinitionAsync(
            workspaceId, reusableTemplateId, contactIds, cancellationToken);
        return await _repository.PreviewReusableAsync(
            workspaceId, source.Id, definition, contactIds, cancellationToken);
    }

    public async Task<int> ExecuteAsync(
        Guid workspaceId,
        Guid reusableTemplateId,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default)
    {
        var (source, definition) = await LoadDefinitionAsync(
            workspaceId, reusableTemplateId, contactIds, cancellationToken);
        return await _repository.ApplyReusableAsync(
            workspaceId, source.Id, definition, contactIds, cancellationToken);
    }

    private async Task<(DynamicFormTemplate Source, ReusableContactTemplateDefinition Definition)> LoadDefinitionAsync(
        Guid workspaceId,
        Guid reusableTemplateId,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("Un espace de travail actif est requis.", nameof(workspaceId));
        if (reusableTemplateId == Guid.Empty)
            throw new ArgumentException("Un modèle réutilisable est requis.", nameof(reusableTemplateId));
        if (contactIds is not null && contactIds.Any(id => id == Guid.Empty))
            throw new ArgumentException("La sélection contient un identifiant de contact invalide.", nameof(contactIds));

        var source = await _catalog.GetByIdAsync(reusableTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné est introuvable dans cet espace de travail.");
        if (source.WorkspaceId != workspaceId ||
            source.OwnerEntityId is not null ||
            !source.IsReusable && !source.IsSystem ||
            !string.Equals(source.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Seuls les modèles réutilisables de type Client de cet espace de travail peuvent être propagés.");

        var definition = new ReusableContactTemplateDefinition(
            source.EntityType,
            source.Blocks.Select(block => new ReusableContactTemplateBlock(
                block.Id,
                block.Name,
                block.DisplayOrder,
                block.Fields.Select(field => new ReusableContactTemplateField(
                    field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson,
                    field.SourceFieldDefinitionId ?? field.Id)).ToArray())).ToArray(),
            source.StandaloneFields?.Select(field => new ReusableContactTemplateField(
                field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson,
                field.SourceFieldDefinitionId ?? field.Id)).ToArray(),
            source.Pages,
            source.Id);

        return (source, definition);
    }
}
