using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// MAUI compatibility adapter for dynamic-form structure operations.
/// Persistence and workspace rules are owned by Application contracts and Infrastructure.
/// </summary>
internal sealed class SqliteDynamicFormStructureService
{
    private readonly IDynamicFormStructureRepository _structureRepository;
    private readonly IDynamicFormBlockTemplateRepository _blockTemplateRepository;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormStructureService(
        IDynamicFormStructureRepository structureRepository,
        IDynamicFormBlockTemplateRepository blockTemplateRepository,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _structureRepository = structureRepository ?? throw new ArgumentNullException(nameof(structureRepository));
        _blockTemplateRepository = blockTemplateRepository ?? throw new ArgumentNullException(nameof(blockTemplateRepository));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
    }

    internal async Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var created = await _structureRepository.AddBlockAsync(templateId, name, cancellationToken);
        return new BlockDefinition
        {
            Id = created.Id, TemplateId = created.TemplateId,
            Name = created.Name, DisplayOrder = created.DisplayOrder
        };
    }

    internal async Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var created = await _structureRepository.AddFieldAsync(blockId, label, fieldType, cancellationToken);
        return new FieldDefinition
        {
            Id = created.Id, BlockDefinitionId = created.BlockId ?? Guid.Empty, Label = created.Label,
            FieldType = created.FieldType, DisplayOrder = created.DisplayOrder,
            OptionsJson = created.OptionsJson
        };
    }

    internal async Task<FieldDefinition> AddStandaloneFieldAsync(
        Guid templateId, Guid pageId, string label, FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var created = await _structureRepository.AddStandaloneFieldAsync(
            templateId, pageId, label, fieldType, cancellationToken);
        return new FieldDefinition
        {
            Id = created.Id,
            BlockDefinitionId = Guid.Empty,
            Label = created.Label,
            FieldType = created.FieldType,
            DisplayOrder = created.DisplayOrder,
            OptionsJson = created.OptionsJson
        };
    }

    internal async Task UpdatePageLayoutAsync(
        Guid templateId,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.UpdatePageLayoutAsync(templateId, pages, cancellationToken);
    }


    internal async Task ReplaceStructureAsync(
        Guid templateId,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateBlock> blocks,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateField> standaloneFields,
        IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.ReplaceStructureAsync(
            templateId, blocks, standaloneFields, pages, cancellationToken);
    }

    internal async Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        await _ensureInitialized(cancellationToken);
        await _structureRepository.UpdateBlockAsync(block.Id, block.Name, block.DisplayOrder, cancellationToken);
    }

    internal async Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(field);
        await _ensureInitialized(cancellationToken);
        await _structureRepository.UpdateFieldAsync(
            field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson, cancellationToken);
    }

    internal async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.DeleteBlockAsync(blockId, cancellationToken);
    }

    internal async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.DeleteFieldAsync(fieldId, cancellationToken);
    }

    internal async Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.MoveBlockAsync(templateId, blockId, offset, cancellationToken);
    }

    internal async Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.MoveFieldAsync(blockId, fieldId, offset, cancellationToken);
    }

    internal async Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.MoveFieldToIndexAsync(blockId, fieldId, targetIndex, cancellationToken);
    }

    internal async Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _structureRepository.MoveFieldToBlockAsync(sourceBlockId, targetBlockId, fieldId, targetIndex, cancellationToken);
    }

    internal async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var templates = await _blockTemplateRepository.GetAllAsync(cancellationToken);
        return templates.Select(ToMaui).ToList();
    }

    internal async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _blockTemplateRepository.GetAsync(blockTemplateId, cancellationToken);
        return template is null ? null : ToMaui(template);
    }

    internal async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(
        string name, string blockName, IReadOnlyList<FieldDefinition> fields,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        ArgumentNullException.ThrowIfNull(fields);
        var saved = await _blockTemplateRepository.SaveAsync(name, blockName, fields.Select(field =>
            new DynamicFormBlockTemplateField(Guid.Empty, field.Label, field.FieldType,
                field.DisplayOrder, field.OptionsJson)).ToList(), cancellationToken);
        return ToMaui(saved);
    }

    internal async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(
        Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var created = await _blockTemplateRepository.AddToTemplateAsync(templateId, blockTemplateId, cancellationToken);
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
