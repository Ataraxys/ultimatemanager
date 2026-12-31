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
        var confirmed = await DisplayAlertAsync(
            "Propager ce modèle",
            $"Remplacer la structure des fiches de tous les clients par « {template.Name} » ? Les valeurs ne seront conservées que si leur identité source stable correspond et si leur type est compatible. Si une valeur ne peut pas être transférée sans risque, la propagation sera refusée et les fiches resteront inchangées.",
            "Propager à tous", "Annuler");
        if (!confirmed) return;
        try
        {
            var count = await _viewModel.ApplyTemplateToAllClientsAsync(template);
            await DisplayAlertAsync("Propagation terminée", $"Le modèle a été appliqué à {count} client(s).", "OK");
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
