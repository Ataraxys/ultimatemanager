using Microsoft.Maui.Controls;
using UltimateManager.Application.Abstractions;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

/// <summary>
/// Shared native destination picker for every dynamic-structure move flow.
/// Keeping the selection sequence here prevents consultation and editing from
/// presenting different choices or resolving duplicate labels differently.
/// </summary>
internal static class MoveMenuSelection
{
    public static async Task<StructureMoveRequest?> SelectAsync(
        ContentPage page,
        IReadOnlyList<MoveContainer> containers)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(containers);

        if (containers.Count == 0)
            return null;

        var containerIndex = 0;
        if (containers.Count > 1)
        {
            var containerLabels = containers
                .Select((container, index) => $"{index + 1}. {container.Label}")
                .ToArray();
            var selectedContainer = await page.DisplayActionSheetAsync(
                "Déplacer vers…", "Annuler", null, containerLabels);
            containerIndex = Array.IndexOf(containerLabels, selectedContainer);
            if (containerIndex < 0)
                return null;
        }

        var choices = containers[containerIndex].Choices;
        if (choices.Count == 0)
            return null;

        var positionLabels = choices
            .Select((choice, index) => $"{index + 1}. {choice.Label}")
            .ToArray();
        var selectedPosition = await page.DisplayActionSheetAsync(
            "Nouvelle position", "Annuler", null, positionLabels);
        var positionIndex = Array.IndexOf(positionLabels, selectedPosition);
        return positionIndex < 0 ? null : choices[positionIndex].Request;
    }
}
