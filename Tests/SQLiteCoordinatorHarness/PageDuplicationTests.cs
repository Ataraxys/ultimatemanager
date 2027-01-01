using UltimateManager.Application.Abstractions;

internal static class PageDuplicationTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static Task CreatesDistinctPageAndNormalizesItems()
    {
        var sourcePageId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var source = new DynamicFormTemplatePage(sourcePageId, "Informations", 1,
        [
            new("Block", blockId, null, 0),
            new("Field", null, fieldId, 1)
        ]);
        var copiedBlockId = Guid.NewGuid();
        var copiedFieldId = Guid.NewGuid();

        var copy = DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            source,
            Guid.NewGuid(),
            [
                new("Field", null, copiedFieldId, 8),
                new("Block", copiedBlockId, null, 4)
            ],
            2);

        Check(copy.Id != source.Id, "A duplicated page reused the source page ID.");
        Check(copy.Title == "Informations (copie)" && copy.DisplayOrder == 2,
            "The duplicated page title or order is incorrect.");
        Check(copy.Items.Count == 2 &&
            copy.Items[0].BlockId == copiedBlockId &&
            copy.Items[1].FieldId == copiedFieldId &&
            copy.Items.Select(item => item.DisplayOrder).SequenceEqual([0, 1]),
            "Duplicated page items were not normalized or preserved.");
        Check(source.Items[0].BlockId == blockId && source.Items[1].FieldId == fieldId,
            "Duplicating a page mutated the source page.");
        return Task.CompletedTask;
    }

    public static Task RemovesDeletedReferencesAndNormalizesPageItems()
    {
        var blockToRemove = Guid.NewGuid();
        var fieldToRemove = Guid.NewGuid();
        var retainedBlock = Guid.NewGuid();
        var retainedField = Guid.NewGuid();
        var pages = new[]
        {
            new DynamicFormTemplatePage(Guid.NewGuid(), "Page A", 0,
            [
                new("Block", blockToRemove, null, 0),
                new("Field", null, fieldToRemove, 1),
                new("Block", retainedBlock, null, 2)
            ]),
            new DynamicFormTemplatePage(Guid.NewGuid(), "Page B", 1,
            [
                new("Field", null, fieldToRemove, 0),
                new("Block", blockToRemove, null, 1),
                new("Field", null, retainedField, 2)
            ])
        };

        var withoutBlock = DynamicFormPageLayoutOperations.RemoveBlockReference(pages, blockToRemove);
        Check(withoutBlock.All(page => page.Items.All(item => item.BlockId != blockToRemove)),
            "A deleted block reference remained in a page.");
        Check(withoutBlock.All(page => page.Items.Select(item => item.DisplayOrder)
            .SequenceEqual(Enumerable.Range(0, page.Items.Count))),
            "Block removal did not normalize item order.");

        var withoutField = DynamicFormPageLayoutOperations.RemoveStandaloneFieldReference(withoutBlock, fieldToRemove);
        Check(withoutField.All(page => page.Items.All(item => item.FieldId != fieldToRemove)),
            "A deleted standalone field reference remained in a page.");
        Check(withoutField[0].Items.Single().BlockId == retainedBlock &&
              withoutField[1].Items.Single().FieldId == retainedField,
            "Reference removal removed unrelated page items.");
        Check(withoutField.All(page => page.Items.Select(item => item.DisplayOrder)
            .SequenceEqual(Enumerable.Range(0, page.Items.Count))),
            "Field removal did not normalize item order.");
        return Task.CompletedTask;
    }

    public static Task DeletesPageByTransferringItemsToAdjacentPage()
    {
        var retainedPageId = Guid.NewGuid();
        var removedPageId = Guid.NewGuid();
        var retainedBlock = Guid.NewGuid();
        var removedField = Guid.NewGuid();
        var pages = new[]
        {
            new DynamicFormTemplatePage(retainedPageId, "Cible", 0,
            [
                new("Block", retainedBlock, null, 0)
            ]),
            new DynamicFormTemplatePage(removedPageId, "À supprimer", 1,
            [
                new("Field", null, removedField, 0)
            ])
        };

        var result = DynamicFormPageLayoutOperations.DeletePageAndTransferItems(pages, removedPageId);
        Check(result.Pages.Count == 1 && result.TargetPageId == retainedPageId,
            "Page deletion did not select the adjacent surviving page.");
        Check(result.Pages[0].Items.Count == 2 &&
              result.Pages[0].Items[0].BlockId == retainedBlock &&
              result.Pages[0].Items[1].FieldId == removedField,
            "Page deletion did not preserve target-first content order and item identity.");
        Check(result.Pages[0].Items.Select(item => item.DisplayOrder).SequenceEqual([0, 1]),
            "Transferred page items were not renumbered.");
        Check(pages.Length == 2 && pages[1].Id == removedPageId,
            "Page deletion mutated the source collection.");

        bool ThrowsLastPage()
        {
            try
            {
                DynamicFormPageLayoutOperations.DeletePageAndTransferItems(
                    [pages[0]], retainedPageId);
                return false;
            }
            catch (InvalidOperationException) { return true; }
        }

        Check(ThrowsLastPage(), "The last page was allowed to be deleted.");
        return Task.CompletedTask;
    }

    public static Task MovesPagesWithoutChangingIdentityOrContents()
    {
        var firstId = Guid.NewGuid();
        var middleId = Guid.NewGuid();
        var lastId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var pages = new[]
        {
            new DynamicFormTemplatePage(firstId, "A", 0, [new("Block", blockId, null, 0)]),
            new DynamicFormTemplatePage(middleId, "B", 1, [new("Field", null, fieldId, 0)]),
            new DynamicFormTemplatePage(lastId, "C", 2, [])
        };

        var moved = DynamicFormPageLayoutOperations.MovePageByOffset(pages, firstId, 2)
            ?? throw new InvalidOperationException("A valid page move returned no result.");
        Check(moved.Select(page => page.Id).SequenceEqual([middleId, lastId, firstId]),
            "Page move produced an unexpected order.");
        Check(moved.Select(page => page.DisplayOrder).SequenceEqual([0, 1, 2]),
            "Page move did not normalize display order.");
        Check(moved[2].Items.Single().BlockId == blockId &&
              moved[0].Items.Single().FieldId == fieldId,
            "Page move changed page contents or stable item references.");
        Check(pages[0].Id == firstId && pages[0].Items.Single().BlockId == blockId,
            "Page move mutated the original page collection.");
        Check(DynamicFormPageLayoutOperations.MovePageByOffset(moved, firstId, 1) is null,
            "Moving the last page beyond the boundary should be a no-op.");
        return Task.CompletedTask;
    }

    public static Task RejectsInvalidOrRepeatedReferences()
    {
        var source = new DynamicFormTemplatePage(Guid.NewGuid(), "Source", 0, []);
        var blockId = Guid.NewGuid();
        var pageId = Guid.NewGuid();

        bool Throws(Action action)
        {
            try { action(); return false; }
            catch (ArgumentException) { return true; }
        }

        Check(Throws(() => DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            source, source.Id, [], 1)), "A duplicate page reused the source ID.");
        Check(Throws(() => DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            source, pageId,
            [new("Block", blockId, null, 0), new("Block", blockId, null, 1)], 1)),
            "A duplicated page accepted repeated block references.");
        Check(Throws(() => DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            source, pageId, [new("Unknown", null, null, 0)], 1)),
            "A duplicated page accepted an unsupported item type.");
        return Task.CompletedTask;
    }
}
