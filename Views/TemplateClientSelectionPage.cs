using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.Views;

public sealed partial class TemplateClientSelectionPage : ContentPage
{
    private readonly EntityTemplate _template;
    private readonly IClientService _clientService;
    private readonly IClientTemplateAssignmentService _formService;
    private readonly IAutomaticBackupService _backupService;
    private readonly Guid? _excludedClientId;
    private readonly ObservableCollection<SelectableClient> _allClients = [];
    private readonly ObservableCollection<SelectableClient> _visibleClients = [];
    private bool _isLoading;

    public TemplateClientSelectionPage(
        EntityTemplate template,
        IClientService clientService,
        IClientTemplateAssignmentService formService,
        IAutomaticBackupService backupService,
        Guid? excludedClientId = null)
    {
        _template = template;
        _clientService = clientService;
        _formService = formService;
        _backupService = backupService;
        _excludedClientId = excludedClientId;
        Title = "Choisir les contacts";

        var search = new SearchBar { Placeholder = "Rechercher un contact", Margin = new Thickness(16, 8) };
        search.TextChanged += (_, args) => Filter(args.NewTextValue);

        var list = new CollectionView
        {
            ItemsSource = _visibleClients,
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var checkBox = new CheckBox { VerticalOptions = LayoutOptions.Center };
                checkBox.SetBinding(CheckBox.IsCheckedProperty, nameof(SelectableClient.IsSelected), BindingMode.TwoWay);
                var name = new Label { VerticalOptions = LayoutOptions.Center, FontAttributes = FontAttributes.Bold };
                name.SetBinding(Label.TextProperty, "Client.FullName");
                var city = new Label { FontSize = 12, TextColor = Colors.Gray };
                city.SetBinding(Label.TextProperty, "Client.City");
                var text = new VerticalStackLayout { Spacing = 2, Children = { name, city } };
                return new Grid
                {
                    Padding = new Thickness(14, 8),
                    ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
                    Children = { checkBox, text }
                }.WithColumn(text, 1);
            })
        };

        var apply = new Button { Text = "Appliquer le modèle aux contacts sélectionnés", Margin = new Thickness(16) };
        apply.Clicked += OnApplyClicked;

        Content = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
            Children = { search, list, apply }
        };
        Grid.SetRow(list, 1);
        Grid.SetRow(apply, 2);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_isLoading || _allClients.Count > 0) return;
        try
        {
            _isLoading = true;
            foreach (var client in await _clientService.GetAllAsync())
            {
                if (_excludedClientId != client.Id)
                    _allClients.Add(new SelectableClient(client));
            }
            Filter(string.Empty);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Chargement impossible", exception.Message, "OK");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void Filter(string? query)
    {
        var normalized = query?.Trim() ?? string.Empty;
        _visibleClients.Clear();
        foreach (var item in _allClients.Where(item =>
                     string.IsNullOrWhiteSpace(normalized) ||
                     item.Client.FullName.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                     item.Client.City.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                     item.Client.TagsDisplay.Contains(normalized, StringComparison.OrdinalIgnoreCase)))
            _visibleClients.Add(item);
    }

    private async void OnApplyClicked(object? sender, EventArgs e)
    {
        var selectedIds = _allClients.Where(item => item.IsSelected).Select(item => item.Client.Id).ToArray();
        if (selectedIds.Length == 0)
        {
            await DisplayAlertAsync("Aucun contact sélectionné", "Sélectionnez au moins un contact.", "OK");
            return;
        }

        if (!await DisplayAlertAsync(
                "Appliquer le modèle",
                $"Appliquer « {_template.Name} » à {selectedIds.Length} contact(s) ? Les valeurs correspondant au même type et libellé seront conservées. Les autres champs et valeurs seront retirés.",
                "Appliquer",
                "Annuler"))
            return;

        try
        {
            var count = await _formService.ApplyTemplateToClientsAsync(_template.Id, selectedIds);
            if (count > 0) await _backupService.SaveAfterChangeAsync();
            await DisplayAlertAsync("Application terminée", $"Le modèle a été appliqué à {count} contact(s).", "OK");
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Application impossible", exception.Message, "OK");
        }
    }

    private sealed partial class SelectableClient(Client client) : ObservableObject
    {
        public Client Client { get; } = client;

        [ObservableProperty]
        private bool isSelected;
    }
}

internal static class TemplateSelectionGridExtensions
{
    public static Grid WithColumn(this Grid grid, View view, int column)
    {
        Grid.SetColumn(view, column);
        return grid;
    }
}
