using UltimateManager.Application.Abstractions;

namespace UltimateManager.ViewModels;

public partial class ClientEditViewModel
{
    private StructureLayout CaptureLayout() => new(
        Pages.ToList(),
        _dynamicRecordViewModel.Blocks.ToDictionary(
            block => block.BlockDefinitionId,
            block => (IReadOnlyList<Guid>)block.Fields.Select(field => field.Id).ToArray()));

    /// <summary>Lists, per compatible container, only the positions that would change the structure.</summary>
    public IReadOnlyList<MoveContainer> GetMoveContainers(StructureElementRef element)
    {
        var layout = CaptureLayout();
        var groups = StructureMoveOperations.BuildMoveOptions(layout, element, DescribeElement);
        return groups.Select(group => new MoveContainer(
            group.Label,
            group.Options.Select(option => new MoveChoice(option.Label, option.Request)).ToArray()))
            .ToArray();
    }

    public async Task RunStructureTransactionAsync(Func<Task> mutation)
    {
        try
        {
            await _dynamicRecordViewModel.RunStructureTransactionAsync(mutation);
        }
        finally
        {
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    public Task MoveBeforeAsync(StructureElementRef element, StructureElementRef anchor)
    {
        var layout = CaptureLayout();
        if (StructureMoveOperations.Locate(layout, element) is not { } source ||
            StructureMoveOperations.Locate(layout, anchor) is not { } target)
            throw new InvalidOperationException("L’emplacement choisi n’existe plus.");

        return MoveElementAsync(new StructureMoveRequest(
            element, source.PageId, source.BlockId, target.PageId, target.BlockId, MovePosition.Before, anchor));
    }

    /// <summary>Applies one logical move, which records at most one Undo step.</summary>
    public async Task MoveElementAsync(StructureMoveRequest request, CancellationToken cancellationToken = default)
    {
        var result = StructureMoveOperations.Move(CaptureLayout(), request);
        if (result.Status == StructureMoveStatus.Rejected)
            throw new InvalidOperationException(result.Error);
        if (result.Status == StructureMoveStatus.Unchanged) return;

        if (request.DestinationBlockId is not Guid targetBlockId)
        {
            await SavePageLayoutAsync(result.Layout.Pages, request.DestinationPageId, cancellationToken);
            return;
        }

        var blocks = _dynamicRecordViewModel.Blocks;
        var source = blocks.First(block => block.BlockDefinitionId == request.SourceBlockId);
        var target = blocks.First(block => block.BlockDefinitionId == targetBlockId);
        var field = source.Fields.First(item => item.Id == request.Element.Id);
        var index = result.Layout.BlockFieldIds[targetBlockId].ToList().IndexOf(field.Id);

        if (source == target)
            await MoveFieldToIndexAsync(source, field, index, cancellationToken);
        else
            await MoveFieldToBlockAsync(source, target, field, index, cancellationToken);

        SelectPage(request.DestinationPageId);
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    private string DescribeElement(StructureElementRef element)
    {
        var name = element.Kind switch
        {
            StructureElementKind.Block => _dynamicRecordViewModel.Blocks
                .FirstOrDefault(block => block.BlockDefinitionId == element.Id)?.Name,
            StructureElementKind.Field => _dynamicRecordViewModel.Blocks.SelectMany(block => block.Fields)
                .Concat(_dynamicRecordViewModel.StandaloneFields)
                .FirstOrDefault(field => field.Id == element.Id)?.Label,
            _ => string.Equals(element.ObjectKey, "agenda-widget", StringComparison.OrdinalIgnoreCase)
                ? "Agenda" : "Historique agenda"
        };
        return string.IsNullOrWhiteSpace(name) ? "(sans nom)" : name;
    }
}
