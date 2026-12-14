using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility adapter for template lifecycle operations.
/// Persistence is delegated to the Application port; legacy MAUI models stay at this boundary.
/// </summary>
internal sealed class SqliteDynamicFormTemplateService
{
    private readonly IDynamicFormTemplateRepository _repository;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormTemplateService(
        IDynamicFormTemplateRepository repository,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
    }

    internal async Task<TemplateDefinition> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _repository.CloneAsync(sourceTemplateId, name, cancellationToken);
        return Map(template);
    }

    internal async Task<TemplateDefinition> CreateTemplateAsync(
        string name,
        string entityType = "Entity",
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _repository.CreateAsync(name, entityType, cancellationToken);
        return Map(template);
    }

    internal async Task DeleteTemplateAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _repository.DeleteAsync(templateId, cancellationToken);
    }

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
