using UltimateManager.Application.Abstractions;

namespace UltimateManager.Views;

public partial class ClientEditPage
{
    private async Task ShowMoveAsync(StructureElementRef element)
    {
        try
        {
            var containers = _viewModel.GetMoveContainers(element);
            if (containers.Count == 0)
            {
                await DisplayAlertAsync("Déplacement", "Aucune autre position n’est disponible.", "OK");
                return;
            }

            var container = containers[0];
            if (containers.Count > 1)
            {
                var labels = containers.Select(item => item.Label).ToArray();
                var selected = await DisplayActionSheetAsync("Déplacer vers…", "Annuler", null, labels);
                var index = Array.IndexOf(labels, selected);
                if (index < 0) return;
                container = containers[index];
            }

            var positions = container.Choices.Select(item => item.Label).ToArray();
            var position = await DisplayActionSheetAsync("Nouvelle position", "Annuler", null, positions);
            var positionIndex = Array.IndexOf(positions, position);
            if (positionIndex < 0) return;

            await _viewModel.MoveElementAsync(container.Choices[positionIndex].Request);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
    }
}
