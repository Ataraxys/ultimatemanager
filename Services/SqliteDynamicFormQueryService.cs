using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Read-only query boundary for dynamic-form templates.
/// Initialization and workspace lifetime remain owned by the application facade.
/// </summary>
internal sealed class SqliteDynamicFormQueryService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteTemplateReader _templateReader;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormQueryService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _templateReader = new SqliteTemplateReader(database, workspaceContext);
        _ensureInitialized = ensureInitialized;
    }

    internal async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                               (template.IsReusable || template.IsSystem) &&
                               template.OwnerEntityId == null)
            .OrderBy(template => template.Name)
            .ToListAsync(), cancellationToken);

        var result = new List<TemplateDefinition>(templates.Count);
        foreach (var template in templates)
            result.Add(await LoadTemplateAsync(template, cancellationToken));

        return result;
    }

    internal async Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _database.ReadAsync(
            connection => connection.FindAsync<EntityTemplate>(templateId),
            cancellationToken);

        return template is null || template.WorkspaceId != _workspaceContext.WorkspaceId
            ? null
            : await LoadTemplateAsync(template, cancellationToken);
    }

    internal Task<TemplateDefinition> LoadTemplateAsync(EntityTemplate template, CancellationToken cancellationToken) =>
        _templateReader.LoadAsync(template, cancellationToken);
}
