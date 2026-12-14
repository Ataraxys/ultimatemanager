using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Coordinates Contact template operations while keeping SQLite persistence
/// behind Application ports implemented by Infrastructure.
/// </summary>
internal sealed class SqliteClientTemplateDistributionService
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<CancellationToken, Task> _ensureClientTable;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;
    private readonly IContactTemplateRepository _contactTemplates;
    private readonly IContactTemplateDistributionRepository _distribution;

    public SqliteClientTemplateDistributionService(
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        IContactTemplateRepository contactTemplates,
        IContactTemplateDistributionRepository distribution)
    {
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
        _ensureClientTable = ensureClientTable ?? throw new ArgumentNullException(nameof(ensureClientTable));
        _getTemplate = getTemplate ?? throw new ArgumentNullException(nameof(getTemplate));
        _contactTemplates = contactTemplates ?? throw new ArgumentNullException(nameof(contactTemplates));
        _distribution = distribution ?? throw new ArgumentNullException(nameof(distribution));
    }

    internal async Task<TemplateDefinition> SaveClientTemplateAsync(
        Guid clientTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));

        var source = await _getTemplate(clientTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure du contact n’existe pas dans cet espace de travail.");
        if (source.Template.OwnerEntityId is null || source.Template.OwnerEntityType != "Client")
            throw new InvalidOperationException("Seule la structure privée d’un contact peut être sauvegardée comme modèle.");

        var snapshot = ToSnapshot(source);
        var reusableId = await _contactTemplates.SaveReusableAsync(
            _workspaceContext.WorkspaceId, name, snapshot, cancellationToken);

        return await _getTemplate(reusableId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sauvegardé est introuvable.");
    }

    internal Task<int> ApplyTemplateToAllClientsAsync(
        Guid templateId,
        CancellationToken cancellationToken = default) =>
        ApplyTemplateToClientsCoreAsync(templateId, null, cancellationToken);

    internal Task<int> ApplyTemplateToClientsAsync(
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
        var source = await _getTemplate(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné est introuvable.");
        if (source.Template.OwnerEntityId is not null)
            throw new InvalidOperationException("Seuls les modèles réutilisables peuvent être propagés.");
        if (!string.Equals(source.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Seuls les modèles de type Client peuvent être propagés aux clients.");

        await _ensureInitialized(cancellationToken);
        await _ensureClientTable(cancellationToken);
        return await _distribution.ApplyReusableAsync(
            _workspaceContext.WorkspaceId,
            source.Template.Id,
            ToSnapshot(source),
            clientIds,
            cancellationToken);
    }

    private static ReusableContactTemplateDefinition ToSnapshot(TemplateDefinition source) =>
        new(
            source.Template.EntityType,
            source.Blocks.Select(block => new ReusableContactTemplateBlock(
                block.Block.Id,
                block.Block.Name,
                block.Block.DisplayOrder,
                block.Fields.Select(field => new ReusableContactTemplateField(
                    field.Label,
                    (UltimateManager.Domain.Enums.FieldType)(int)field.FieldType,
                    field.DisplayOrder,
                    field.OptionsJson)).ToList())).ToList());
}
