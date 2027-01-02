internal static class ExplicitMoveTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static StructureLayout Sample(out Guid page1, out Guid page2, out Guid block1, out Guid block2, out Guid[] f)
    {
        page1 = Guid.NewGuid(); page2 = Guid.NewGuid(); block1 = Guid.NewGuid(); block2 = Guid.NewGuid();
        f = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        return new StructureLayout(
            [
                new(page1, "", 0, [new("Block", block1, null, 0), new("List", null, null, 1, ObjectKey: "meetings")]),
                new(page2, "", 1, [new("Block", block2, null, 0)])
            ],
            new Dictionary<Guid, IReadOnlyList<Guid>> { [block1] = f, [block2] = [] });
    }

    public static Task Order()
    {
        var layout = Sample(out var page, out _, out var block, out _, out var f);
        StructureMoveResult Run(int source, MovePosition position, int? anchor = null) =>
            StructureMoveOperations.Move(layout, new(StructureElementRef.Field(f[source]), page, block, page, block,
                position, anchor is int a ? StructureElementRef.Field(f[a]) : null));
        bool Is(StructureMoveResult result, params int[] order) => result.Status == StructureMoveStatus.Moved &&
            result.Layout.BlockFieldIds[block].SequenceEqual(order.Select(i => f[i]));

        Check(Is(Run(0, MovePosition.Before, 2), 1, 0, 2), "Moving down before an anchor landed at the wrong index.");
        Check(Is(Run(0, MovePosition.After, 2), 1, 2, 0), "Moving down after an anchor failed.");
        Check(Is(Run(2, MovePosition.Before, 0), 2, 0, 1), "Moving up before an anchor failed.");
        Check(Is(Run(0, MovePosition.End), 1, 2, 0), "Moving to the end failed.");
        Check(Run(0, MovePosition.Before, 1).Status == StructureMoveStatus.Unchanged &&
            Run(2, MovePosition.End).Status == StructureMoveStatus.Unchanged &&
            Run(1, MovePosition.Before, 1).Status == StructureMoveStatus.Unchanged, "A move without effect was reported as a change.");
        return Task.CompletedTask;
    }

    public static Task Containers()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var f);
        var field = StructureElementRef.Field(f[1]);
        var moved = StructureMoveOperations.Move(layout, new(field, page1, block1, page2, block2, MovePosition.End));
        Check(moved.Status == StructureMoveStatus.Moved && moved.Layout.BlockFieldIds[block2].SequenceEqual([f[1]]) &&
            moved.Layout.BlockFieldIds[block1].SequenceEqual([f[0], f[2]]), "Cross-block move lost or duplicated a field.");

        var list = StructureMoveOperations.Move(layout, new(StructureElementRef.List("meetings"), page1, null, page2, null,
            MovePosition.Before, StructureElementRef.Block(block2)));
        Check(list.Status == StructureMoveStatus.Moved && list.Layout.Pages[0].Items.Count == 1 &&
            list.Layout.Pages[1].Items[0].ObjectKey == "meetings", "Cross-page list move failed.");

        Check(StructureMoveOperations.Move(layout, new(field, page1, block1, page2, null, MovePosition.End)).Status ==
            StructureMoveStatus.Rejected, "A block field must not leave blocks.");
        Check(StructureMoveOperations.Move(layout, new(field, page2, block1, page2, block2, MovePosition.End)).Status ==
            StructureMoveStatus.Rejected, "A stale source was accepted.");
        Check(StructureMoveOperations.GetDestinations(layout, field).All(item => item.BlockId is not null),
            "A page was offered to a block field.");
        return Task.CompletedTask;
    }
    public static Task DestinationsExcludeSelfAndKeepCompatibleContainers()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var fields);
        var source = StructureElementRef.Field(fields[2]);
        var destinations = StructureMoveOperations.GetDestinations(layout, source);

        Check(destinations.All(destination => destination.BlockId is not null),
            "A field move offered an incompatible page-level destination.");
        var sameBlock = destinations.Single(destination => destination.PageId == page1 && destination.BlockId == block1);
        Check(sameBlock.Anchors.Count == 2 &&
              sameBlock.Anchors.All(anchor => !anchor.Is(source)),
            "The source field was offered as its own destination anchor.");
        Check(destinations.Any(destination => destination.PageId == page2 && destination.BlockId == block2),
            "A compatible block on another page was omitted.");

        var endNoOp = StructureMoveOperations.Move(layout, new(
            source, page1, block1, page1, block1, MovePosition.End));
        Check(endNoOp.Status == StructureMoveStatus.Unchanged,
            "Moving the last field to the end should not create a change.");

        return Task.CompletedTask;
    }

    public static Task BlockMovesStayAtPageLevelAndPreserveIdentity()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var fields);
        var source = StructureElementRef.Block(block1);
        var destinations = StructureMoveOperations.GetDestinations(layout, source);
        Check(destinations.All(destination => destination.BlockId is null),
            "A block was offered a nested block destination.");

        var moved = StructureMoveOperations.Move(layout, new(
            source, page1, null, page2, null, MovePosition.Before, StructureElementRef.Block(block2)));
        Check(moved.Status == StructureMoveStatus.Moved &&
              moved.Layout.Pages.Single(page => page.Id == page1).Items.All(item => item.BlockId != block1) &&
              moved.Layout.Pages.Single(page => page.Id == page2).Items[0].BlockId == block1 &&
              moved.Layout.BlockFieldIds[block1].SequenceEqual(fields),
            "Moving a block across pages changed its identity or child fields.");

        var stale = StructureMoveOperations.Move(layout, new(
            source, page1, null, page2, null, MovePosition.Before, StructureElementRef.Block(Guid.NewGuid())));
        Check(stale.Status == StructureMoveStatus.Rejected,
            "A block move accepted a missing anchor.");
        return Task.CompletedTask;
    }

    public static Task FieldMovesAcrossBlocksPreserveStableIdentityAndOrder()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var fields);
        var source = StructureElementRef.Field(fields[1]);
        var moved = StructureMoveOperations.Move(layout, new(
            source, page1, block1, page2, block2, MovePosition.End));

        Check(moved.Status == StructureMoveStatus.Moved,
            "A compatible field move between blocks was rejected.");
        Check(moved.Layout.BlockFieldIds[block1].SequenceEqual([fields[0], fields[2]]) &&
              moved.Layout.BlockFieldIds[block2].SequenceEqual([fields[1]]),
            "A cross-block field move lost, duplicated or reordered unrelated fields.");
        Check(moved.Layout.BlockFieldIds.Values.Sum(items => items.Count(id => id == fields[1])) == 1,
            "The moved field identity must occur exactly once.");

        var stale = StructureMoveOperations.Move(layout, new(
            source, page1, block1, page2, block2, MovePosition.Before,
            StructureElementRef.Field(Guid.NewGuid())));
        Check(stale.Status == StructureMoveStatus.Rejected,
            "A cross-block field move accepted an anchor that does not exist.");
        return Task.CompletedTask;
    }

    public static Task SharedMoveOptionsKeepDuplicateLabelsDistinctByIdentity()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var fields);
        var extraField = Guid.NewGuid();
        var expandedFields = new[] { fields[0], fields[1], extraField, fields[2] };
        layout = layout with
        {
            BlockFieldIds = new Dictionary<Guid, IReadOnlyList<Guid>>
            {
                [block1] = expandedFields,
                [block2] = []
            }
        };
        var source = StructureElementRef.Field(fields[1]);
        var groups = StructureMoveOperations.BuildMoveOptions(layout, source, _ => "Coordonnées");

        Check(groups.Count == 2, "The shared builder omitted a compatible destination block.");
        Check(groups.Select(group => group.Label).Distinct(StringComparer.Ordinal).Count() == groups.Count,
            "Destination labels must remain distinguishable even when page titles are identical.");
        var sameBlock = groups.Single(group => group.Label.Contains("Page 1", StringComparison.Ordinal));
        var anchors = sameBlock.Options.Where(option => option.Request.Anchor is not null)
            .Select(option => option.Request.Anchor!).DistinctBy(anchor => anchor.Id).ToArray();
        Check(anchors.Length == 2 && anchors.All(anchor => anchor.Id != source.Id),
            "Duplicate display labels must retain distinct stable anchor identities.");
        Check(groups.SelectMany(group => group.Options).All(option =>
                StructureMoveOperations.Move(layout, option.Request).Status == StructureMoveStatus.Moved),
            "The shared builder returned an invalid or no-op move option.");

        var resultingOrders = sameBlock.Options.Select(option =>
                string.Join(",", StructureMoveOperations.Move(layout, option.Request)
                    .Layout.BlockFieldIds[block1]))
            .ToArray();
        Check(resultingOrders.Distinct(StringComparer.Ordinal).Count() == resultingOrders.Length,
            "The shared builder exposed multiple labels for the same resulting field order.");
        Check(sameBlock.Options.Any(option => option.Label == "À la fin"),
            "The terminal position should be presented as 'À la fin', not as an after-last duplicate.");
        return Task.CompletedTask;
    }

    public static Task DuplicateBlockNamesAndListMovesRemainUnambiguous()
    {
        var layout = Sample(out var page1, out var page2, out var block1, out var block2, out var fields);
        var duplicateBlock = Guid.NewGuid();
        var firstPage = layout.Pages.Single(page => page.Id == page1);
        layout = layout with
        {
            Pages = layout.Pages.Select(page => page.Id != page1 ? page :
                page with { Items = page.Items.Append(new DynamicFormTemplatePageItem(
                    "Block", duplicateBlock, null, page.Items.Count)).ToArray() }).ToArray(),
            BlockFieldIds = new Dictionary<Guid, IReadOnlyList<Guid>>
            {
                [block1] = fields,
                [block2] = [],
                [duplicateBlock] = []
            }
        };

        var groups = StructureMoveOperations.BuildMoveOptions(
            layout, StructureElementRef.Field(fields[0]),
            element => element.Kind == StructureElementKind.Block ? "Coordonnées" : "Champ");
        var samePageGroups = groups.Where(group => group.Label.StartsWith("Page 1", StringComparison.Ordinal)).ToArray();
        Check(samePageGroups.Length == 2 &&
              samePageGroups.Select(group => group.Label).Distinct(StringComparer.Ordinal).Count() == 2,
            "Same-named blocks on one page must have distinct destination labels.");

        var listOptions = StructureMoveOperations.BuildMoveOptions(
            layout, StructureElementRef.List("meetings"), _ => "Agenda");
        Check(listOptions.Count > 0 &&
              listOptions.SelectMany(group => group.Options).All(option =>
                  StructureMoveOperations.Move(layout, option.Request).Status == StructureMoveStatus.Moved),
            "List items should expose only valid effective move positions.");
        var movedList = StructureMoveOperations.Move(layout, new(
            StructureElementRef.List("meetings"), page1, null, page2, null,
            MovePosition.End));
        Check(movedList.Status == StructureMoveStatus.Moved &&
              movedList.Layout.Pages.Single(page => page.Id == page2).Items.Any(item =>
                  item.Type == "List" && item.ObjectKey == "meetings"),
            "Moving a list page item must preserve its stable object key.");

        return Task.CompletedTask;
    }

    public static Task StandaloneFieldMovesRemainAtPageLevelAndPreserveIdentity()
    {
        var layout = Sample(out var page1, out var page2, out _, out var block2, out _);
        var standaloneId = Guid.NewGuid();
        layout = layout with
        {
            Pages = layout.Pages.Select(page => page.Id != page1 ? page :
                page with
                {
                    Items = page.Items.Append(new DynamicFormTemplatePageItem(
                        "Field", null, standaloneId, page.Items.Count)).ToArray()
                }).ToArray()
        };

        var source = StructureElementRef.Field(standaloneId);
        var destinations = StructureMoveOperations.GetDestinations(layout, source);
        Check(destinations.All(destination => destination.BlockId is null),
            "A standalone field was offered a nested block destination.");

        var groups = StructureMoveOperations.BuildMoveOptions(layout, source, _ => "Champ autonome");
        Check(groups.Count == 2 &&
              groups.SelectMany(group => group.Options).All(option =>
                  StructureMoveOperations.Move(layout, option.Request).Status == StructureMoveStatus.Moved),
            "Standalone field options must be valid and effective.");

        var moved = StructureMoveOperations.Move(layout, new(
            source, page1, null, page2, null, MovePosition.Before, StructureElementRef.Block(block2)));
        var destinationItems = moved.Layout.Pages.Single(page => page.Id == page2).Items;
        Check(moved.Status == StructureMoveStatus.Moved &&
              destinationItems.Any(item => item.Type == "Field" && item.FieldId == standaloneId) &&
              moved.Layout.Pages.SelectMany(page => page.Items)
                  .Count(item => item.Type == "Field" && item.FieldId == standaloneId) == 1,
            "Moving a standalone field must preserve its GUID exactly once.");

        return Task.CompletedTask;
    }

}
