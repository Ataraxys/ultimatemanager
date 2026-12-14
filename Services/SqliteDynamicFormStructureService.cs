using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// MAUI compatibility adapter for reusable block-template operations.
/// Persistence and workspace rules are owned by Infrastructure.
/// </summary>
internal sealed class SqliteDynamicFormStructureService
{
    private readonly IDynamicFormBlockTemplateRepository _repository;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormStructureService(
        IDynamicFormBlockTemplateRepository repository,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
    }

    internal async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var templates = await _repository.GetAllAsync(cancellationToken);
        return templates.Select(ToMaui).ToList();
    }

    internal async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _repository.GetAsync(blockTemplateId, cancellationToken);
        return template is null ? null : ToMaui(template);
    }

    internal async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(
        string name, string blockName, IReadOnlyList<FieldDefinition> fields,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        ArgumentNullException.ThrowIfNull(fields);
        var saved = await _repository.SaveAsync(name, blockName, fields.Select(field =>
            new DynamicFormBlockTemplateField(Guid.Empty, field.Label, field.FieldType,
                field.DisplayOrder, field.OptionsJson)).ToList(), cancellationToken);
        return ToMaui(saved);
    }

    internal async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(
        Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var created = await _repository.AddToTemplateAsync(templateId, blockTemplateId, cancellationToken);
        return new BlockDefinitionModel
        {
            Block = new BlockDefinition
            {
                Id = created.Id, TemplateId = created.TemplateId,
                Name = created.Name, DisplayOrder = created.DisplayOrder
            },
            Fields = created.Fields.Select(field => new FieldDefinition
            {
                Id = field.Id, BlockDefinitionId = created.Id, Label = field.Label,
                FieldType = field.FieldType, DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToList()
        };
    }

    private static BlockTemplateDefinition ToMaui(DynamicFormBlockTemplate template) =>
        new()
        {
            Template = new BlockTemplate
            {
                Id = template.Id, WorkspaceId = template.WorkspaceId, Name = template.Name,
                BlockName = template.BlockName, CreatedAt = template.CreatedAt, UpdatedAt = template.UpdatedAt
            },
            Fields = template.Fields.Select(field => new BlockTemplateField
            {
                Id = field.Id, BlockTemplateId = template.Id, Label = field.Label,
                FieldType = field.FieldType, DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToList()
        };
}
