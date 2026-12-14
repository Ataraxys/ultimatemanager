using UltimateManager.Application.Abstractions;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Coordinates private Contact template provisioning and repairs the dynamic
/// record structure when an existing private template is reused.
/// </summary>
public sealed class EnsurePrivateContactTemplate
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IContactTemplateProvisioningRepository _provisioningRepository;
    private readonly IContactDynamicFormRepository _dynamicFormRepository;

    public EnsurePrivateContactTemplate(
        IWorkspaceContext workspaceContext,
        IContactTemplateProvisioningRepository provisioningRepository,
        IContactDynamicFormRepository dynamicFormRepository)
    {
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _provisioningRepository = provisioningRepository ?? throw new ArgumentNullException(nameof(provisioningRepository));
        _dynamicFormRepository = dynamicFormRepository ?? throw new ArgumentNullException(nameof(dynamicFormRepository));
    }

    public async Task<ContactTemplateProvisioningResult> ExecuteAsync(
        Guid workspaceId,
        Guid contactId,
        Guid sourceTemplateId,
        ReusableContactTemplateDefinition? source,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var activeWorkspaceId = _workspaceContext.WorkspaceId;
        if (activeWorkspaceId == Guid.Empty || workspaceId != activeWorkspaceId)
            throw new InvalidOperationException("Le provisionnement doit utiliser l’espace de travail actif.");
        if (contactId == Guid.Empty)
            throw new ArgumentException("L’identifiant du contact est requis.", nameof(contactId));
        if (sourceTemplateId == Guid.Empty && source is not null)
            throw new ArgumentException("Un snapshot source ne peut pas exister sans modèle source.", nameof(source));
        if (source is not null && !string.Equals(source.EntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Seuls les modèles de contact peuvent être provisionnés.");

        var result = await _provisioningRepository.EnsurePrivateAsync(
            activeWorkspaceId, contactId, sourceTemplateId, source, cancellationToken);

        if (!result.WasCreated)
            await _dynamicFormRepository.EnsureRecordTemplateExistsAsync(result.RecordId, cancellationToken);

        return result;
    }
}