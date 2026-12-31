using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class TemplatesPage : ContentPage
{
    private readonly TemplatesViewModel _viewModel;
    private readonly TemplateClientSelectionPageFactory _selectionPageFactory;

    public TemplatesPage(TemplatesViewModel viewModel, TemplateClientSelectionPageFactory selectionPageFactory)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _selectionPageFactory = selectionPageFactory ?? throw new ArgumentNullException(nameof(selectionPageFactory));
        BindingContext = viewModel;
        _viewModel.AddRequested += OnAddRequested;
        _viewModel.TemplateSelected += OnTemplateSelected;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnAddRequested(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Nouveau modèle", "Nom du modèle", "Créer", "Annuler", "Ex. Éleveur");
        if (!string.IsNullOrWhiteSpace(name))
        {
            await _viewModel.CreateAsync(name);
        }
    }

    private async void OnTemplateSelected(object? sender, EntityTemplate template)
    {
        if (template.IsSystem) return;
        await Shell.Current.GoToAsync($"TemplateEditorPage?id={template.Id}");
    }

    private async void OnTemplateTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: EntityTemplate template })
        {
            await _viewModel.SelectCommand.ExecuteAsync(template);
        }
    }

    private async void OnApplyToSelectedClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsBusy || sender is not Button { BindingContext: EntityTemplate template } ||
            template.OwnerEntityId is not null || !template.IsReusable ||
            string.Equals(template.EntityType, "ClientPage", StringComparison.OrdinalIgnoreCase))
            return;

        var page = _selectionPageFactory.Create(template);
        await Navigation.PushModalAsync(new NavigationPage(page));
    }

    private async void OnApplyToAllClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsBusy || sender is not Button { BindingContext: EntityTemplate template } ||
            string.Equals(template.EntityType, "ClientPage", StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            var preview = await _viewModel.PreviewTemplateToAllClientsAsync(template);
            if (preview.TargetContactCount == 0)
            {
                await DisplayAlertAsync("Aucun contact", "Aucun contact de cet espace de travail ne peut recevoir ce modèle.", "OK");
                return;
            }

            var summary =
                $"Structure cible : {preview.TargetPageCount} page(s), {preview.TargetBlockCount} bloc(s), {preview.TargetFieldCount} champ(s), {preview.TargetListCount} liste(s)\n" +
                $"Contacts concernés : {preview.TargetContactCount}\n" +
                $"Contacts avec des valeurs dynamiques : {preview.ContactsWithExistingValues}\n" +
                $"Valeurs pouvant être conservées : {preview.ValuesToPreserve}\n\n" +
                "Les valeurs ne sont transférées que par identité source stable et type compatible.";

            if (!preview.CanApply)
            {
                var reasons = string.Join("\n• ", preview.BlockingReasons);
                await DisplayAlertAsync(
                    "Propagation bloquée",
                    $"{summary}\n\n{preview.ContactsBlocked} contact(s) nécessitent une résolution avant propagation :\n• {reasons}\n\nAucune fiche n’a été modifiée.",
                    "OK");
                return;
            }

            if (!await DisplayAlertAsync(
                    "Aperçu de la propagation",
                    $"{summary}\n\nAucune valeur ne sera supprimée silencieusement. Confirmer l’application du modèle « {template.Name} » à tous les contacts ?",
                    "Propager à tous",
                    "Annuler"))
                return;

            var count = await _viewModel.ApplyTemplateToAllClientsAsync(template);
            await DisplayAlertAsync("Propagation terminée", $"Le modèle a été appliqué à {count} contact(s).", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Propagation impossible", exception.Message, "OK");
        }
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (sender is not SwipeItem { BindingContext: EntityTemplate template } || template.IsSystem ||
            !await DisplayAlertAsync(
                "Supprimer le modèle",
                $"Supprimer « {template.Name} » ? Cette action est irréversible.",
                "Supprimer",
                "Annuler"))
        {
            return;
        }

        try
        {
            await _viewModel.DeleteAsync(template);
        }
        catch (InvalidOperationException exception)
        {
            await DisplayAlertAsync("Suppression impossible", exception.Message, "OK");
        }
    }
}
