using UltimateManager.Application.Clients;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Backups;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class TemplatesPage : ContentPage
{
    private readonly TemplatesViewModel _viewModel;
    private readonly IClientService _clientService;
    private readonly IDynamicFormCommands _formCommands;
    private readonly IAutomaticBackupService _backupService;

    public TemplatesPage(
        TemplatesViewModel viewModel,
        IClientService clientService,
        IDynamicFormCommands formCommands,
        IAutomaticBackupService backupService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _clientService = clientService;
        _formCommands = formCommands;
        _backupService = backupService;
        BindingContext = viewModel;
        _viewModel.AddRequested += OnAddRequested;
        _viewModel.TemplateSelected += OnTemplateSelected;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _viewModel.LoadAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Chargement des modèles impossible", exception.Message, "OK");
        }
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
            template.OwnerClientId is not null)
            return;

        var page = new TemplateClientSelectionPage(
            template,
            _clientService,
            _formCommands,
            _backupService);
        await Navigation.PushModalAsync(new NavigationPage(page));
    }

    private async void OnApplyToAllClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsBusy || sender is not Button { BindingContext: EntityTemplate template }) return;
        var confirmed = await DisplayAlertAsync(
            "Propager ce modèle",
            $"Remplacer la structure des fiches de tous les clients par « {template.Name} » ? Les valeurs dont le type et le libellé correspondent seront conservées. Les autres champs et leurs valeurs seront retirés. Cette action est irréversible.",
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
