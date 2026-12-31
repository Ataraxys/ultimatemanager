using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Resolves snapshot identities to detached field definitions before the ViewModel
/// recreates observable presentation items. Restored items must not mutate history snapshots.
/// </summary>
internal static class DynamicRecordStructureRestoreMapper
{
    internal sealed record RestoredField(FieldDefinition Definition, string? SerializedValue);

    internal sealed record RestoredBlock(
        Guid Id, string Name, bool IsUnlocked, IReadOnlyList<RestoredField> Fields);

    internal sealed record RestorePlan(
        IReadOnlyList<RestoredBlock> Blocks,
        IReadOnlyList<RestoredField> StandaloneFields,
        Guid SelectedPageId);

    internal static RestorePlan Create(
        TemplateDefinition template,
        DynamicRecordStructureSnapshotData data)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);

        var plan = DynamicRecordStructureSnapshotOperations.CreateRestorePlan(
            data.Structure.Blocks.Select(block => new DynamicRecordSnapshotBlockDefinition(
                block.Id, block.Name, block.DisplayOrder,
                block.Fields.Select(field => new DynamicRecordSnapshotFieldDefinition(field.Id, field.DisplayOrder)).ToArray())),
            data.Structure.StandaloneFields.Select(field =>
                new DynamicRecordSnapshotFieldDefinition(field.Id, field.DisplayOrder)),
            data.Values,
            data.UnlockedBlockIds,
            template.Pages.OrderBy(page => page.DisplayOrder).Select(page => page.Id),
            data.SelectedPageId);

        var blocks = plan.Blocks.Select(block =>
        {
            var definition = template.Blocks.First(item => item.Block.Id == block.Id);
            var fields = block.Fields.Select(field =>
                new RestoredField(CloneFieldDefinition(definition.Fields.First(item => item.Id == field.Id)),
                    field.SerializedValue)).ToArray();
            return new RestoredBlock(block.Id, block.Name, block.IsUnlocked, fields);
        }).ToArray();

        var standaloneFields = plan.StandaloneFields.Select(field =>
            new RestoredField(
                CloneFieldDefinition(template.StandaloneFields.First(item => item.Id == field.Id)),
                field.SerializedValue)).ToArray();

        return new RestorePlan(blocks, standaloneFields, plan.SelectedPageId);
    }

    private static FieldDefinition CloneFieldDefinition(FieldDefinition source) => new()
    {
        Id = source.Id,
        BlockDefinitionId = source.BlockDefinitionId,
        SourceFieldDefinitionId = source.SourceFieldDefinitionId,
        Label = source.Label,
        FieldType = source.FieldType,
        DisplayOrder = source.DisplayOrder,
        OptionsJson = source.OptionsJson
    };
}
