using UltimateManager.Application.Abstractions;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Validates and applies a reusable Contact template to all or selected Contacts.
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

    public async Task<int> ExecuteAsync(
        Guid workspaceId,
        Guid reusableTemplateId,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("Un espace de travail actif est requis.", nameof(workspaceId));
        if (reusableTemplateId == Guid.Empty)
            throw new ArgumentException("Un modèle réutilisable est requis.", nameof(reusableTemplateId));

        var source = await _catalog.GetByIdAsync(reusableTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné est introuvable dans cet espace de travail.");
        if (source.WorkspaceId != workspaceId ||
            source.OwnerEntityId is not null ||
            !string.Equals(source.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Seuls les modèles réutilisables de type Client de cet espace de travail peuvent être propagés.");

        if (contactIds is not null && contactIds.Any(id => id == Guid.Empty))
            throw new ArgumentException("La sélection contient un identifiant de contact invalide.", nameof(contactIds));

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

        return await _repository.ApplyReusableAsync(
            workspaceId, source.Id, definition, contactIds, cancellationToken);
    }
}
