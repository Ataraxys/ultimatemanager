using UltimateManager.Application.Abstractions;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class ClientEditPage
{
    private async Task PasteClipboardAsync()
    {
        if (_clipboardBlock is { } blockSnapshot)
        {
            await CompletePasteAsync(async () => { await PasteBlockAsync(blockSnapshot); });
            return;
        }

        if (_clipboardField is not { } fieldSnapshot) return;

        // The destination is chosen before any mutation: cancelling leaves no Undo step.
        var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
        var pageBlockIds = page?.Items.Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase))
            .Select(item => item.BlockId).ToHashSet() ?? [];
        var targets = _viewModel.EditableDynamicBlocks
            .Where(item => !item.IsStandaloneGroup && pageBlockIds.Contains(item.BlockDefinitionId)).ToList();
        var choices = new[] { "Champ indépendant" }
            .Concat(targets.Select((item, index) => $"{index + 1}. {item.Name}")).ToArray();
        var destination = await DisplayActionSheetAsync("Coller le champ dans…", "Annuler", null, choices);
        var choiceIndex = Array.IndexOf(choices, destination);
        if (choiceIndex < 0) return;

        await CompletePasteAsync(async () =>
        {
            if (choiceIndex == 0)
                await PasteStandaloneFieldAsync(fieldSnapshot);
            else
                await PasteBlockFieldAsync(targets[choiceIndex - 1], fieldSnapshot);
        });
    }

    private async void OnPasteBeforeInsertionClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button) return;

        if (_clipboardBlock is { } blockSnapshot &&
            button.BindingContext is DynamicRecordBlockItem { IsStandaloneGroup: false } targetBlock)
        {
            await CompletePasteAsync(async () =>
            {
                var pasted = await PasteBlockAsync(blockSnapshot);
                await _viewModel.MoveBeforeAsync(
                    StructureElementRef.Block(pasted.BlockDefinitionId),
                    StructureElementRef.Block(targetBlock.BlockDefinitionId));
            });
        }
        else if (_clipboardField is { } fieldSnapshot &&
                 button.BindingContext is DynamicRecordFieldItem targetField &&
                 _viewModel.FindBlock(targetField) is { } parent)
        {
            await CompletePasteAsync(async () =>
            {
                var pasted = parent.IsStandaloneGroup
                    ? await PasteStandaloneFieldAsync(fieldSnapshot)
                    : await PasteBlockFieldAsync(parent, fieldSnapshot);
                await _viewModel.MoveBeforeAsync(
                    StructureElementRef.Field(pasted.Id), StructureElementRef.Field(targetField.Id));
            });
        }
    }

    private async void OnPasteAtPageEndClicked(object? sender, EventArgs e) => await PasteClipboardAsync();

    private async Task CompletePasteAsync(Func<Task> mutation)
    {
        try
        {
            await _viewModel.RunStructureTransactionAsync(mutation);
            // In structure editing the draft is persisted as a whole: values of new fields
            // cannot be written before their definitions exist.
            if (!_viewModel.IsStructureEditing)
                await _viewModel.SaveDynamicAsync();
            _clipboardBlock = null;
            _clipboardField = null;
            IsCopyModeActive = false;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Collage impossible", exception.Message, "OK");
        }
    }

    private async Task<DynamicRecordBlockItem> PasteBlockAsync(ClipboardBlockSnapshot snapshot)
    {
        var pasted = await _viewModel.AddBlockAsync($"{snapshot.Name} (copie)");
        foreach (var field in snapshot.Fields)
            await PasteBlockFieldAsync(pasted, field);
        return pasted;
    }

    private async Task<DynamicRecordFieldItem> PasteBlockFieldAsync(
        DynamicRecordBlockItem block, ClipboardFieldSnapshot snapshot)
    {
        await _viewModel.AddFieldAsync(block, snapshot.Type, snapshot.Label);
        var pasted = block.Fields.LastOrDefault()
            ?? throw new InvalidOperationException("Le champ n’a pas pu être créé.");
        await RestoreClipboardFieldAsync(pasted, snapshot);
        return pasted;
    }

    private async Task<DynamicRecordFieldItem> PasteStandaloneFieldAsync(ClipboardFieldSnapshot snapshot)
    {
        var existingIds = _viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).Select(item => item.Id).ToHashSet();
        await _viewModel.AddStandaloneFieldAsync(snapshot.Type, snapshot.Label);
        var pasted = _viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields)
            .FirstOrDefault(item => !existingIds.Contains(item.Id))
            ?? throw new InvalidOperationException("Le champ n’a pas pu être créé.");
        await RestoreClipboardFieldAsync(pasted, snapshot);
        return pasted;
    }

    private async Task RestoreClipboardFieldAsync(DynamicRecordFieldItem target, ClipboardFieldSnapshot snapshot)
    {
        if (target.IsDropdown && !string.IsNullOrWhiteSpace(snapshot.OptionsJson))
        {
            var options = System.Text.Json.JsonSerializer.Deserialize<List<string>>(snapshot.OptionsJson) ?? [];
            if (options.Count >= 2)
                await _viewModel.UpdateFieldOptionsAsync(target, string.Join("; ", options));
        }
        if (!string.IsNullOrWhiteSpace(snapshot.ValueJson))
            target.RestoreSerializedValue(snapshot.ValueJson);
    }
}
