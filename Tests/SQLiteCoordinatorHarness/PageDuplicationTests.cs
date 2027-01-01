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
