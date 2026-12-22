using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Creates detached draft copies of reusable block templates.
/// New identities are assigned to the block and every field so edits to a draft
/// cannot mutate or collide with the reusable source template.
/// </summary>
internal static class DynamicRecordBlockTemplateOperations
{
    internal static BlockDefinitionModel CreateDraftBlock(
        BlockTemplateDefinition source,
        Guid templateId,
        int displayOrder,
        Func<Guid>? createId = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(source.Template);
        ArgumentNullException.ThrowIfNull(source.Fields);
        if (templateId == Guid.Empty)
            throw new ArgumentException("A target template identifier is required.", nameof(templateId));
        if (displayOrder < 0)
            throw new ArgumentOutOfRangeException(nameof(displayOrder));

        createId ??= Guid.NewGuid;
        var blockId = createId();
        if (blockId == Guid.Empty)
            throw new InvalidOperationException("The block identifier generator returned an empty identifier.");
        var generatedIds = new HashSet<Guid> { blockId };

        var fields = source.Fields
            .OrderBy(field => field.DisplayOrder)
            .Select((field, index) =>
            {
                ArgumentNullException.ThrowIfNull(field);
                var fieldId = createId();
                if (fieldId == Guid.Empty || !generatedIds.Add(fieldId))
                    throw new InvalidOperationException("The field identifier generator returned a duplicate or empty identifier.");

                return new FieldDefinition
                {
                    Id = fieldId,
                    BlockDefinitionId = blockId,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = index,
                    OptionsJson = field.OptionsJson
                };
            })
            .ToList();

        return new BlockDefinitionModel
        {
            Block = new BlockDefinition
            {
                Id = blockId,
                TemplateId = templateId,
                Name = source.Template.BlockName,
                DisplayOrder = displayOrder
            },
            Fields = fields
        };
    }
}
