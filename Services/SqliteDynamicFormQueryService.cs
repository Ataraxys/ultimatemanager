using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility query facade. The application catalog owns the read contract;
/// this class maps it to the historical MAUI models still consumed by the UI.
/// </summary>
internal sealed class SqliteDynamicFormQueryService
{
    private readonly SqliteTemplateReader _templateReader;
    private readonly IDynamicFormTemplateCatalog _catalog;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormQueryService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog catalog,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _templateReader = new SqliteTemplateReader(database, workspaceContext);
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _ensureInitialized = ensureInitialized;
    }

    internal async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var templates = await _catalog.GetAvailableAsync(cancellationToken);
        return templates.Select(Map).ToArray();
    }

    internal async Task<TemplateDefinition?> GetTemplateAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _catalog.GetByIdAsync(templateId, cancellationToken);
        return template is null ? null : Map(template);
    }

    internal Task<TemplateDefinition> LoadTemplateAsync(
        EntityTemplate template,
        CancellationToken cancellationToken) =>
        _templateReader.LoadAsync(template, cancellationToken);

    private static TemplateDefinition Map(DynamicFormTemplate source) =>
        new()
        {
            Template = new EntityTemplate
            {
                Id = source.Id,
                WorkspaceId = source.WorkspaceId,
                OwnerEntityId = source.OwnerEntityId,
                OwnerEntityType = source.OwnerEntityType,
                IsReusable = source.IsReusable,
                IsSystem = source.IsSystem,
                Name = source.Name,
                EntityType = source.EntityType,
                CreatedAt = source.CreatedAt,
                UpdatedAt = source.UpdatedAt
            },
            Blocks = source.Blocks.Select(block => new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.Id,
                    TemplateId = source.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Fields = block.Fields.Select(field => new FieldDefinition
                {
                    Id = field.Id,
                    BlockDefinitionId = block.Id,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }).ToList()
            }).ToList()
        };
}
