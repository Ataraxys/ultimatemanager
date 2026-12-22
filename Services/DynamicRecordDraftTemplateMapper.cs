using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>Maps a captured draft structure into the legacy template persistence contract.</summary>
internal static class DynamicRecordDraftTemplateMapper
{
    internal static TemplateDefinition Create(
        Guid templateId,
        string name,
        string entityType,
        IReadOnlyList<DynamicFormTemplatePage> pages,
        DynamicRecordSnapshotCapturePlan plan)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(plan);
        return new TemplateDefinition
        {
            Template = new EntityTemplate { Id = templateId, Name = name, EntityType = entityType },
            Pages = pages.ToList(),
            Blocks = plan.Blocks.Select(block => new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Fields = block.Fields.Select(ToFieldDefinition).ToList()
            }).ToList(),
            StandaloneFields = plan.StandaloneFields.Select(field =>
                ToFieldDefinition(field with { BlockDefinitionId = Guid.Empty })).ToList()
        };
    }

    private static FieldDefinition ToFieldDefinition(DynamicRecordSnapshotCaptureField field) => new()
    {
        Id = field.Id,
        BlockDefinitionId = field.BlockDefinitionId,
        Label = field.Label,
        FieldType = Enum.Parse<FieldType>(field.FieldType, ignoreCase: false),
        DisplayOrder = field.DisplayOrder,
        OptionsJson = field.OptionsJson ?? string.Empty
    };
}
