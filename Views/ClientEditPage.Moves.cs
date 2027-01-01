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

            var request = await MoveMenuSelection.SelectAsync(this, containers);
            if (request is not null)
                await _viewModel.MoveElementAsync(request);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
    }
}
