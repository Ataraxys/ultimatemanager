using UltimateManager.Application.Abstractions;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Validates and snapshots a private Contact template as a reusable template.
/// Persistence details remain behind the template repository port.
/// </summary>
public sealed class SaveReusableContactTemplate
{
    private readonly IDynamicFormTemplateCatalog _catalog;
    private readonly IContactTemplateRepository _repository;

    public SaveReusableContactTemplate(
        IDynamicFormTemplateCatalog catalog,
        IContactTemplateRepository repository)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<Guid> ExecuteAsync(
        Guid workspaceId,
        Guid privateTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("Un espace de travail actif est requis.", nameof(workspaceId));
        if (privateTemplateId == Guid.Empty)
            throw new ArgumentException("Un modèle source est requis.", nameof(privateTemplateId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));

        var source = await _catalog.GetByIdAsync(privateTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure du contact n’existe pas dans cet espace de travail.");
        if (source.WorkspaceId != workspaceId ||
            source.OwnerEntityId is null ||
            !string.Equals(source.OwnerEntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Seule la structure privée d’un contact de cet espace de travail peut être sauvegardée comme modèle.");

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

        return await _repository.SaveReusableAsync(workspaceId, name.Trim(), definition, cancellationToken);
    }
}
