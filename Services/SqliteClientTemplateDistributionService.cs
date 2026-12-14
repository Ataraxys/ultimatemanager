using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility boundary for Contact template workflows. Business validation
/// and persistence are handled by Application use cases and repository ports.
/// </summary>
internal sealed class SqliteClientTemplateDistributionService
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<CancellationToken, Task> _ensureClientTable;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;
    private readonly UltimateManager.Application.UseCases.SaveReusableContactTemplate _saveReusableTemplate;
    private readonly UltimateManager.Application.UseCases.ApplyReusableContactTemplate _applyReusableTemplate;

    public SqliteClientTemplateDistributionService(
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<CancellationToken, Task> ensureClientTable,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate,
        UltimateManager.Application.UseCases.SaveReusableContactTemplate saveReusableTemplate,
        UltimateManager.Application.UseCases.ApplyReusableContactTemplate applyReusableTemplate)
    {
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
        _ensureClientTable = ensureClientTable ?? throw new ArgumentNullException(nameof(ensureClientTable));
        _getTemplate = getTemplate ?? throw new ArgumentNullException(nameof(getTemplate));
        _saveReusableTemplate = saveReusableTemplate ?? throw new ArgumentNullException(nameof(saveReusableTemplate));
        _applyReusableTemplate = applyReusableTemplate ?? throw new ArgumentNullException(nameof(applyReusableTemplate));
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
