using System.Collections.ObjectModel;
using System.Text.Json;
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
    private string _searchQuery = string.Empty;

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

        var searchEntry = new Entry
        {
            Placeholder = "Rechercher un contact, une ville ou un tag",
            Margin = new Thickness(12, 4),
            HeightRequest = 46,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing
        };
        searchEntry.SetDynamicResource(Entry.TextColorProperty, "TextPrimary");
        searchEntry.SetDynamicResource(Entry.PlaceholderColorProperty, "TextSecondary");
        searchEntry.SetDynamicResource(Entry.BackgroundColorProperty, "Surface");
        searchEntry.TextChanged += (_, args) => Filter(args.NewTextValue);

        var searchCard = new Border
        {
            Margin = new Thickness(16, 8),
            Padding = new Thickness(8, 0),
            StrokeThickness = 1,
            Content = searchEntry
        };
        searchCard.SetDynamicResource(Border.BackgroundColorProperty, "Surface");
        searchCard.SetDynamicResource(Border.StrokeProperty, "Border");

        var list = new CollectionView
        {
            ItemsSource = _visibleClients,
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var checkBox = new CheckBox { VerticalOptions = LayoutOptions.Center };
                checkBox.SetDynamicResource(CheckBox.ColorProperty, "Accent");
                checkBox.SetBinding(CheckBox.IsCheckedProperty, nameof(SelectableClient.IsSelected), BindingMode.TwoWay);
                var name = new Label { VerticalOptions = LayoutOptions.Center, FontAttributes = FontAttributes.Bold };
                name.SetBinding(Label.TextProperty, "Client.FullName");
                name.SetDynamicResource(Label.TextColorProperty, "TextPrimary");
                var tags = new Label { FontSize = 11, LineBreakMode = LineBreakMode.TailTruncation };
                tags.SetBinding(Label.TextProperty, "Client.TagsDisplay");
                tags.SetDynamicResource(Label.TextColorProperty, "Accent");
                var city = new Label { FontSize = 12 };
                city.SetBinding(Label.TextProperty, "Client.City");
                city.SetDynamicResource(Label.TextColorProperty, "TextSecondary");
                var text = new VerticalStackLayout { Spacing = 2, Children = { name, tags, city } };
                var row = new Grid
                {
                    Padding = new Thickness(12, 8),
                    ColumnDefinitions =
                    {
                        new ColumnDefinition(GridLength.Auto),
                        new ColumnDefinition(GridLength.Star)
                    },
                    ColumnSpacing = 10,
                    Children = { checkBox, text }
                };
                Grid.SetColumn(text, 1);
                var card = new Border
                {
                    Margin = new Thickness(12, 4),
                    Padding = 0,
                    StrokeThickness = 1,
                    Content = row
                };
                card.SetDynamicResource(Border.BackgroundColorProperty, "Surface");
                card.SetDynamicResource(Border.StrokeProperty, "Border");
                return card;
            })
        };

        var apply = new Button { Text = "Appliquer le modèle aux contacts sélectionnés", Margin = new Thickness(16) };
        apply.Clicked += OnApplyClicked;

        var bulkTagsButton = new ImageButton
        {
            Source = "tag.svg",
            WidthRequest = 48,
            HeightRequest = 48,
            Padding = 12,
            CornerRadius = 14,
            BackgroundColor = Colors.Transparent
        };
        SemanticProperties.SetDescription(bulkTagsButton, "Ajouter des tags aux contacts sélectionnés");
        bulkTagsButton.SetDynamicResource(ImageButton.SourceProperty, "TagIconSource");
        bulkTagsButton.SetDynamicResource(ImageButton.BackgroundColorProperty, "SurfaceAlt");
        bulkTagsButton.Clicked += OnBulkAddTagsClicked;

        var searchAndTags = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            Children = { searchCard, bulkTagsButton }
        };
        Grid.SetColumn(bulkTagsButton, 1);

        Content = new Grid
        {
            BackgroundColor = Colors.Transparent,
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
            Children = { searchAndTags, list, apply }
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
        _searchQuery = query?.Trim() ?? string.Empty;
        var normalized = _searchQuery;
        _visibleClients.Clear();
        foreach (var item in _allClients.Where(item =>
                     string.IsNullOrWhiteSpace(normalized) ||
                     item.Client.FullName.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                     item.Client.City.Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                     item.Client.TagsDisplay.Contains(normalized, StringComparison.OrdinalIgnoreCase)))
            _visibleClients.Add(item);
    }

    private async void OnBulkAddTagsClicked(object? sender, EventArgs e)
    {
        var selectedClients = _allClients.Where(item => item.IsSelected).ToArray();
        if (selectedClients.Length == 0)
        {
            await DisplayAlertAsync(
                "Aucun contact sélectionné",
                "Cochez d’abord les contacts auxquels vous souhaitez ajouter un tag.",
                "OK");
            return;
        }

        var availableTags = _allClients
            .SelectMany(item => ParseTags(item.Client.TagsJson))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(tag => tag, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var picker = new TagSelectionPage(
            $"Ajouter des tags · {selectedClients.Length} contact(s)",
            availableTags,
            Array.Empty<string>(),
            allowMultiple: true,
            onSave: async tags =>
            {
                if (tags.Count == 0)
                    return;

                var updatedCount = 0;
                foreach (var item in selectedClients)
                {
                    var client = item.Client;
                    var previousTags = client.TagsJson;
                    var previousUpdatedAt = client.UpdatedAt;
                    var mergedTags = ParseTags(previousTags)
                        .Concat(tags)
                        .Distinct(StringComparer.CurrentCultureIgnoreCase)
                        .ToArray();

                    if (mergedTags.SequenceEqual(ParseTags(previousTags), StringComparer.CurrentCultureIgnoreCase))
                        continue;

                    client.TagsJson = JsonSerializer.Serialize(mergedTags);
                    client.UpdatedAt = DateTime.UtcNow;
                    try
                    {
                        var updated = await _clientService.UpdateAsync(client);
                        client.TagsJson = updated.TagsJson;
                        client.UpdatedAt = updated.UpdatedAt;
                        updatedCount++;
                    }
                    catch
                    {
                        client.TagsJson = previousTags;
                        client.UpdatedAt = previousUpdatedAt;
                        throw new InvalidOperationException(
                            $"Les tags ont été ajoutés à {updatedCount} contact(s) avant l’échec. Vous pouvez relancer l’opération sans créer de doublons.");
                    }
                }

                if (updatedCount > 0)
                    await _backupService.SaveAfterChangeAsync();

                Filter(_searchQuery);
            });

        var navigation = new NavigationPage(picker);
        navigation.SetDynamicResource(NavigationPage.BarBackgroundColorProperty, "Surface");
        navigation.SetDynamicResource(NavigationPage.BarTextColorProperty, "TextPrimary");
        await Navigation.PushModalAsync(navigation);
    }

    private static IReadOnlyList<string> ParseTags(string? tagsJson)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<string>>(tagsJson ?? "[]") ?? [])
                .Where(tag => !string.IsNullOrWhiteSpace(tag))
                .Select(tag => tag.Trim())
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async void OnApplyClicked(object? sender, EventArgs e)
    {
        var selectedIds = _allClients.Where(item => item.IsSelected).Select(item => item.Client.Id).ToArray();
        if (selectedIds.Length == 0)
        {
            await DisplayAlertAsync("Aucun contact sélectionné", "Sélectionnez au moins un contact.", "OK");
            return;
        }

        try
        {
            var preview = await _formService.PreviewTemplateToClientsAsync(_template.Id, selectedIds);
            if (preview.TargetContactCount == 0)
            {
                await DisplayAlertAsync("Aucun contact disponible", "Aucun des contacts sélectionnés n’est disponible dans cet espace de travail.", "OK");
                return;
            }

            var summary =
                $"Structure cible : {preview.TargetPageCount} page(s), {preview.TargetBlockCount} bloc(s), {preview.TargetFieldCount} champ(s), {preview.TargetListCount} liste(s)\n" +
                $"Contacts sélectionnés : {preview.RequestedContactCount}\n" +
                $"Contacts concernés : {preview.TargetContactCount}\n" +
                $"Contacts introuvables dans cet espace : {preview.MissingContactCount}\n" +
                $"Contacts concernés : {preview.TargetContactCount}\n" +
                $"Contacts avec des valeurs dynamiques : {preview.ContactsWithExistingValues}\n" +
                $"Valeurs pouvant être conservées : {preview.ValuesToPreserve}";

            if (!preview.CanApply)
            {
                var reasons = string.Join("\n• ", preview.BlockingReasons);
                await DisplayAlertAsync(
                    "Application bloquée",
                    $"{summary}\n\n{preview.ContactsBlocked} fiche(s) bloquée(s), {preview.MissingContactCount} contact(s) introuvable(s) :\n• {reasons}\n\nAucune fiche n’a été modifiée.",
                    "OK");
                return;
            }

            if (!await DisplayAlertAsync(
                    "Aperçu de l’application",
                    $"Appliquer « {_template.Name} » ?\n\n{summary}\n\nLes valeurs ne sont conservées que par identité source stable et type compatible. Aucune valeur ne sera supprimée silencieusement.",
                    "Appliquer",
                    "Annuler"))
                return;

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
