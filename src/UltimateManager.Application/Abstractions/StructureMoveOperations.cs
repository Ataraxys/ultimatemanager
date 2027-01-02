namespace UltimateManager.Application.Abstractions;

public enum StructureElementKind { Block, Field, List }

public enum MovePosition { Before, After, End }

/// <summary>Stable identity of a movable element: a GUID, or the object key for a list. Never a label.</summary>
public sealed record StructureElementRef(StructureElementKind Kind, Guid Id, string? ObjectKey = null)
{
    public static StructureElementRef Block(Guid id) => new(StructureElementKind.Block, id);
    public static StructureElementRef Field(Guid id) => new(StructureElementKind.Field, id);
    public static StructureElementRef List(string objectKey) => new(StructureElementKind.List, Guid.Empty, objectKey);

    public bool Is(StructureElementRef other) => Kind == other.Kind && Id == other.Id &&
        string.Equals(ObjectKey, other.ObjectKey, StringComparison.OrdinalIgnoreCase);
}

/// <summary>A destination is a page (block = null) or a block of that page, plus an optional anchor.</summary>
public sealed record StructureMoveRequest(
    StructureElementRef Element,
    Guid SourcePageId,
    Guid? SourceBlockId,
    Guid DestinationPageId,
    Guid? DestinationBlockId,
    MovePosition Position,
    StructureElementRef? Anchor = null);

public sealed record StructureLayout(
    IReadOnlyList<DynamicFormTemplatePage> Pages,
    IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> BlockFieldIds);

public enum StructureMoveStatus { Moved, Unchanged, Rejected }

public sealed record StructureMoveResult(StructureMoveStatus Status, StructureLayout Layout, string? Error = null);

public sealed record StructureDestination(
    Guid PageId,
    Guid? BlockId,
    IReadOnlyList<StructureElementRef> Anchors);

/// <summary>One valid destination and its resulting positions, expressed using stable element IDs.</summary>
public sealed record StructureMoveOption(string Label, StructureMoveRequest Request);

public sealed record StructureMoveOptionGroup(string Label, IReadOnlyList<StructureMoveOption> Options);

public static class StructureMoveOperations
{
    public static (Guid PageId, Guid? BlockId)? Locate(StructureLayout layout, StructureElementRef element)
    {
        foreach (var page in layout.Pages)
        {
            if (page.Items.Any(item => ToRef(item)?.Is(element) == true))
                return (page.Id, null);
            if (element.Kind != StructureElementKind.Field) continue;
            foreach (var item in page.Items)
                if (item.BlockId is Guid blockId &&
                    layout.BlockFieldIds.TryGetValue(blockId, out var fields) && fields.Contains(element.Id))
                    return (page.Id, blockId);
        }
        return null;
    }

    /// <summary>Only compatible containers are returned; anchors exclude the moved element.</summary>
    public static IReadOnlyList<StructureDestination> GetDestinations(StructureLayout layout, StructureElementRef element)
    {
        if (Locate(layout, element) is not { } source) return [];
        var pages = layout.Pages.OrderBy(page => page.DisplayOrder);

        // A block field stays in a block. Blocks, lists and standalone fields stay at page level.
        if (source.BlockId is not null)
            return pages.SelectMany(page => OrderedRefs(page)
                .Where(item => item.Kind == StructureElementKind.Block)
                .Select(item => new StructureDestination(page.Id, item.Id,
                    FieldsOf(layout, item.Id).Where(id => id != element.Id).Select(StructureElementRef.Field).ToArray())))
                .ToArray();

        return pages.Select(page => new StructureDestination(page.Id, null,
            OrderedRefs(page).Where(item => !item.Is(element)).ToArray())).ToArray();
    }

    /// <summary>
    /// Builds the same valid, non-no-op position choices for every UI. Labels are presentation-only;
    /// requests retain stable IDs and are revalidated by Move when applied.
    /// </summary>
    public static IReadOnlyList<StructureMoveOptionGroup> BuildMoveOptions(
        StructureLayout layout,
        StructureElementRef element,
        Func<StructureElementRef, string> describeElement)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(describeElement);

        if (Locate(layout, element) is not { } source)
            return [];

        var pages = layout.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var groups = new List<StructureMoveOptionGroup>();

        foreach (var destination in GetDestinations(layout, element))
        {
            var candidates = destination.Anchors.SelectMany(anchor => new[]
            {
                (Label: $"Avant : {describeElement(anchor)}", Position: MovePosition.Before, Anchor: (StructureElementRef?)anchor),
                (Label: $"Après : {describeElement(anchor)}", Position: MovePosition.After, Anchor: (StructureElementRef?)anchor)
            }).Append((Label: "À la fin", Position: MovePosition.End, Anchor: null));

            var options = new List<(StructureMoveOption Option, StructureLayout Result)>();
            foreach (var candidate in candidates)
            {
                var request = new StructureMoveRequest(
                    element, source.PageId, source.BlockId, destination.PageId, destination.BlockId,
                    candidate.Position, candidate.Anchor);
                var result = Move(layout, request);
                if (result.Status != StructureMoveStatus.Moved)
                    continue;

                var duplicateIndex = options.FindIndex(existing => HasSameArrangement(existing.Result, result.Layout));
                var option = new StructureMoveOption(candidate.Label, request);
                if (duplicateIndex >= 0)
                {
                    // Prefer the concise terminal choice over "After: last item" when both mean the same thing.
                    if (candidate.Position == MovePosition.End)
                        options[duplicateIndex] = (option, result.Layout);
                    continue;
                }

                options.Add((option, result.Layout));
            }

            if (options.Count == 0)
                continue;

            var pageIndex = pages.FindIndex(page => page.Id == destination.PageId);
            if (pageIndex < 0)
                continue;

            var label = $"Page {pageIndex + 1} {pages[pageIndex].Title}".TrimEnd();
            if (destination.BlockId is Guid blockId)
            {
                var blockOrder = OrderedRefs(pages[pageIndex])
                    .Where(item => item.Kind == StructureElementKind.Block)
                    .ToList();
                var blockIndex = blockOrder.FindIndex(item => item.Id == blockId);
                label += $" › Bloc {blockIndex + 1} {describeElement(StructureElementRef.Block(blockId))}";
            }

            groups.Add(new StructureMoveOptionGroup(label, options.Select(item => item.Option).ToArray()));
        }

        return groups;
    }

    private static bool HasSameArrangement(StructureLayout left, StructureLayout right)
    {
        if (left.Pages.Count != right.Pages.Count || left.BlockFieldIds.Count != right.BlockFieldIds.Count)
            return false;

        for (var index = 0; index < left.Pages.Count; index++)
        {
            var leftPage = left.Pages[index];
            var rightPage = right.Pages.FirstOrDefault(page => page.Id == leftPage.Id);
            if (rightPage is null || !OrderedRefs(leftPage).SequenceEqual(OrderedRefs(rightPage)))
                return false;
        }

        foreach (var (blockId, fields) in left.BlockFieldIds)
            if (!right.BlockFieldIds.TryGetValue(blockId, out var otherFields) || !fields.SequenceEqual(otherFields))
                return false;

        return true;
    }

    public static StructureMoveResult Move(StructureLayout layout, StructureMoveRequest request)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(request);

        if (Locate(layout, request.Element) is not { } source ||
            source.PageId != request.SourcePageId || source.BlockId != request.SourceBlockId)
            return Reject(layout, "L’élément à déplacer n’est plus à son emplacement d’origine.");

        var destination = GetDestinations(layout, request.Element).FirstOrDefault(item =>
            item.PageId == request.DestinationPageId && item.BlockId == request.DestinationBlockId);
        if (destination is null)
            return Reject(layout, "Cette destination n’est pas compatible avec l’élément.");

        if (request.Position != MovePosition.End && request.Anchor?.Is(request.Element) == true)
            return new(StructureMoveStatus.Unchanged, layout);

        var target = destination.Anchors.ToList();
        var index = target.Count;
        if (request.Position != MovePosition.End)
        {
            index = request.Anchor is null ? -1 : target.FindIndex(item => item.Is(request.Anchor));
            if (index < 0)
                return Reject(layout, "Le repère choisi n’existe plus dans la destination.");
            if (request.Position == MovePosition.After) index++;
        }
        target.Insert(index, request.Element);

        if (request.DestinationBlockId is Guid destinationBlockId)
        {
            var fields = layout.BlockFieldIds.ToDictionary(pair => pair.Key, pair => pair.Value);
            var ordered = target.Select(item => item.Id).ToArray();
            if (request.SourceBlockId == destinationBlockId)
            {
                if (FieldsOf(layout, destinationBlockId).SequenceEqual(ordered))
                    return new(StructureMoveStatus.Unchanged, layout);
            }
            else
            {
                var sourceBlockId = request.SourceBlockId!.Value;
                fields[sourceBlockId] = FieldsOf(layout, sourceBlockId).Where(id => id != request.Element.Id).ToArray();
            }
            fields[destinationBlockId] = ordered;
            return new(StructureMoveStatus.Moved, layout with { BlockFieldIds = fields });
        }

        var sourcePage = layout.Pages.First(page => page.Id == source.PageId);
        if (source.PageId == request.DestinationPageId &&
            OrderedRefs(sourcePage).SequenceEqual(target))
            return new(StructureMoveStatus.Unchanged, layout);

        // Items are reused (not rebuilt) so that their identifiers and metadata survive the move.
        var items = layout.Pages.SelectMany(page => page.Items).ToList();
        var pages = layout.Pages.Select(page =>
        {
            IEnumerable<StructureElementRef> refs;
            if (page.Id == request.DestinationPageId) refs = target;
            else if (page.Id == source.PageId) refs = OrderedRefs(page).Where(item => !item.Is(request.Element));
            else return page;
            return page with
            {
                Items = refs.Select((itemRef, order) =>
                    items.First(item => ToRef(item)!.Is(itemRef)) with { DisplayOrder = order }).ToArray()
            };
        }).ToArray();
        return new(StructureMoveStatus.Moved, layout with { Pages = pages });
    }

    private static StructureMoveResult Reject(StructureLayout layout, string error) =>
        new(StructureMoveStatus.Rejected, layout, error);

    private static IReadOnlyList<Guid> FieldsOf(StructureLayout layout, Guid blockId) =>
        layout.BlockFieldIds.TryGetValue(blockId, out var fields) ? fields : [];

    private static IEnumerable<StructureElementRef> OrderedRefs(DynamicFormTemplatePage page) =>
        page.Items.OrderBy(item => item.DisplayOrder).Select(ToRef).OfType<StructureElementRef>();

    private static StructureElementRef? ToRef(DynamicFormTemplatePageItem item) => item switch
    {
        { BlockId: Guid id } when string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) =>
            StructureElementRef.Block(id),
        { FieldId: Guid id } when string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) =>
            StructureElementRef.Field(id),
        { ObjectKey: { Length: > 0 } key } when string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) =>
            StructureElementRef.List(key),
        _ => null
    };
}
