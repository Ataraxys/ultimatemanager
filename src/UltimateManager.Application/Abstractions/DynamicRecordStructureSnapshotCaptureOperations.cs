namespace UltimateManager.Application.Abstractions;

public sealed record DynamicRecordSnapshotCaptureField(
    Guid Id, Guid BlockDefinitionId, string Label, string FieldType,
    int DisplayOrder, string? OptionsJson);

public sealed record DynamicRecordSnapshotCaptureBlock(
    Guid Id, string Name, int DisplayOrder, IReadOnlyList<DynamicRecordSnapshotCaptureField> Fields);

public sealed record DynamicRecordSnapshotCapturePlan(
    IReadOnlyList<DynamicRecordSnapshotCaptureBlock> Blocks,
    IReadOnlyList<DynamicRecordSnapshotCaptureField> StandaloneFields);

/// <summary>Pure, ordered projection of draft structure definitions for snapshot capture.</summary>
public static class DynamicRecordStructureSnapshotCaptureOperations
{
    public static DynamicRecordSnapshotCapturePlan CreatePlan(
        IEnumerable<DynamicRecordSnapshotCaptureBlock> blocks,
        IEnumerable<DynamicRecordSnapshotCaptureField> standaloneFields)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(standaloneFields);

        var orderedBlocks = blocks
            .OrderBy(block => block.DisplayOrder)
            .Select(block => block with
            {
                Fields = block.Fields.OrderBy(field => field.DisplayOrder).ToArray()
            })
            .ToArray();
        var orderedStandaloneFields = standaloneFields
            .OrderBy(field => field.DisplayOrder)
            .ToArray();

        return new DynamicRecordSnapshotCapturePlan(orderedBlocks, orderedStandaloneFields);
    }
}
