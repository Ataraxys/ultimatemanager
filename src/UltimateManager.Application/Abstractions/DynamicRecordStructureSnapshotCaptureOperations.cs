using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace UltimateManager.Application.Abstractions;

public sealed record DynamicRecordSnapshotCaptureField(
    Guid Id, Guid BlockDefinitionId, string Label, string FieldType,
    int DisplayOrder, string? OptionsJson);

public sealed record DynamicRecordSnapshotCaptureBlock(
    Guid Id, string Name, int DisplayOrder, IReadOnlyList<DynamicRecordSnapshotCaptureField> Fields);

public sealed record DynamicRecordSnapshotCapturePlan(
    IReadOnlyList<DynamicRecordSnapshotCaptureBlock> Blocks,
    IReadOnlyList<DynamicRecordSnapshotCaptureField> StandaloneFields);

/// <summary>Detached data envelope stored alongside the legacy template snapshot.</summary>
public sealed record DynamicRecordStructureSnapshotData(
    DynamicRecordSnapshotCapturePlan Structure,
    IReadOnlyDictionary<Guid, string> Values,
    IReadOnlySet<Guid> UnlockedBlockIds,
    Guid SelectedPageId);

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
            .Select(block =>
            {
                ArgumentNullException.ThrowIfNull(block);
                ArgumentNullException.ThrowIfNull(block.Fields);
                var fields = block.Fields
                    .Select(field => field ?? throw new ArgumentException("Snapshot fields cannot contain null entries.", nameof(blocks)))
                    .OrderBy(field => field.DisplayOrder)
                    .ToArray();
                return block with { Fields = Array.AsReadOnly(fields) };
            })
            .OrderBy(block => block.DisplayOrder)
            .ToArray();
        var orderedStandaloneFields = standaloneFields
            .Select(field => field ?? throw new ArgumentException("Standalone snapshot fields cannot contain null entries.", nameof(standaloneFields)))
            .OrderBy(field => field.DisplayOrder)
            .ToArray();

        return new DynamicRecordSnapshotCapturePlan(
            Array.AsReadOnly(orderedBlocks),
            Array.AsReadOnly(orderedStandaloneFields));
    }

    /// <summary>Combines structure and draft metadata into a detached snapshot payload.</summary>
    public static DynamicRecordStructureSnapshotData CreateSnapshotData(
        DynamicRecordSnapshotCapturePlan structure,
        IReadOnlyDictionary<Guid, string> values,
        IEnumerable<Guid> unlockedBlockIds,
        IEnumerable<Guid> pageIds,
        Guid selectedPageId)
    {
        ArgumentNullException.ThrowIfNull(structure);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(unlockedBlockIds);
        ArgumentNullException.ThrowIfNull(pageIds);

        var availablePageIds = pageIds.ToArray();
        return new DynamicRecordStructureSnapshotData(
            CreatePlan(structure.Blocks, structure.StandaloneFields),
            new ReadOnlyDictionary<Guid, string>(new Dictionary<Guid, string>(values)),
            unlockedBlockIds.ToFrozenSet(),
            DynamicRecordStructureSnapshotOperations.ResolveSelectedPageId(availablePageIds, selectedPageId));
    }
}
