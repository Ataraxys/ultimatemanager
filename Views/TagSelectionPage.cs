using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Controls.Shapes;

namespace UltimateManager.Views;

public sealed partial class TagSelectionPage : ContentPage
{
    private const string AllContactsOption = "Tous les contacts";
    private readonly ObservableCollection<TagSelectionOption> _options = [];
    private readonly bool _allowMultiple;
    private readonly Func<IReadOnlyList<string>, Task> _onSave;
    private readonly Entry _newTagEntry;

    public TagSelectionPage(
        string title,
        IEnumerable<string> availableTags,
        IEnumerable<string>? selectedTags,
        bool allowMultiple,
        Func<IReadOnlyList<string>, Task> onSave)
    {
        _allowMultiple = allowMultiple;
        _onSave = onSave ?? throw new ArgumentNullException(nameof(onSave));
        Title = title;

        var selected = new HashSet<string>(selectedTags ?? [], StringComparer.CurrentCultureIgnoreCase);
        if (!allowMultiple)
        {
            var allOption = new TagSelectionOption(AllContactsOption, selected.Count == 0);
            allOption.PropertyChanged += OnOptionPropertyChanged;
            _options.Add(allOption);
        }

        foreach (var tag in availableTags
                     .Where(tag => !string.IsNullOrWhiteSpace(tag))
                     .Select(tag => tag.Trim())
                     .Distinct(StringComparer.CurrentCultureIgnoreCase)
                     .OrderBy(tag => tag, StringComparer.CurrentCultureIgnoreCase))
        {
            var option = new TagSelectionOption(tag, selected.Contains(tag));
            option.PropertyChanged += OnOptionPropertyChanged;
            _options.Add(option);
        }

        _newTagEntry = new Entry
        {
            Placeholder = "Nom du nouveau tag",
            ReturnType = ReturnType.Done
        };
        _newTagEntry.SetDynamicResource(Entry.TextColorProperty, "TextPrimary");
        _newTagEntry.SetDynamicResource(Entry.PlaceholderColorProperty, "TextSecondary");
        _newTagEntry.SetDynamicResource(Entry.BackgroundColorProperty, "Surface");

        var list = new CollectionView
        {
            ItemsSource = _options,
            HeightRequest = 300,
            MinimumHeightRequest = 160,
            SelectionMode = SelectionMode.None,
            EmptyView = new Label
            {
                Text = allowMultiple ? "Aucun tag pour le moment. Créez-en un ci-dessus." : "Aucun tag disponible.",
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(12, 24)
            },
            ItemTemplate = new DataTemplate(() =>
            {
                var checkBox = new CheckBox { VerticalOptions = LayoutOptions.Center };
                checkBox.SetDynamicResource(CheckBox.ColorProperty, "Accent");
                checkBox.SetBinding(CheckBox.IsCheckedProperty, nameof(TagSelectionOption.IsSelected), BindingMode.TwoWay);
                var label = new Label { VerticalOptions = LayoutOptions.Center, FontSize = 15 };
                label.SetBinding(Label.TextProperty, nameof(TagSelectionOption.Name));
                label.SetDynamicResource(Label.TextColorProperty, "TextPrimary");
                var row = new Grid
                {
                    Padding = new Thickness(12, 8),
                    ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
                    Children = { checkBox, label }
                };
                Grid.SetColumn(label, 1);
                return new Border
                {
                    Padding = new Thickness(4, 2),
                    StrokeThickness = 0,
                    BackgroundColor = Colors.Transparent,
                    Content = row
                };
            })
        };

        var addTagButton = new Button { Text = "Ajouter", Padding = new Thickness(14, 8), FontSize = 13 };
        addTagButton.Clicked += OnAddTagClicked;
        var createRow = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
            Children = { _newTagEntry, addTagButton },
            IsVisible = allowMultiple
        };
        Grid.SetColumn(addTagButton, 1);

        var saveButton = new Button { Text = allowMultiple ? "Enregistrer les tags" : "Afficher les contacts" };
        saveButton.Clicked += OnSaveClicked;
        var cancelButton = new Button { Text = "Annuler", BackgroundColor = Colors.Transparent };
        cancelButton.SetDynamicResource(Button.TextColorProperty, "TextSecondary");
        cancelButton.Clicked += async (_, _) => await Navigation.PopModalAsync();

        var footer = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 8,
            Children = { saveButton, cancelButton }
        };
        Grid.SetColumn(cancelButton, 1);

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(18, 14),
            Spacing = 12,
            Children =
            {
                new Label { Text = allowMultiple ? "Sélectionnez un ou plusieurs tags pour ce contact." : "Filtrez le répertoire par tag. Aucun tag sélectionné affiche tous les contacts." },
                createRow,
                new BoxView { HeightRequest = 1 },
                list,
                footer
            }
        };
        if (content.Children[0] is Label intro)
            intro.SetDynamicResource(Label.TextColorProperty, "TextSecondary");

        var card = new Border
        {
            StrokeThickness = 1,
            Padding = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(20) },
            Content = content,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(12)
        };
        card.SetDynamicResource(Border.BackgroundColorProperty, "Surface");
        card.SetDynamicResource(Border.StrokeProperty, "BorderBrush");

        var backdrop = new Grid { BackgroundColor = Color.FromArgb("#66000000"), Children = { card } };
        Content = backdrop;
        BackgroundColor = Colors.Transparent;
    }

    private void OnOptionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_allowMultiple || e.PropertyName != nameof(TagSelectionOption.IsSelected) ||
            sender is not TagSelectionOption { IsSelected: true } selected)
            return;

        foreach (var option in _options)
            if (!ReferenceEquals(option, selected))
                option.IsSelected = false;
    }

    private void OnAddTagClicked(object? sender, EventArgs e)
    {
        var name = _newTagEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
            return;

        var existing = _options.FirstOrDefault(option =>
            string.Equals(option.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (existing is not null)
        {
            existing.IsSelected = true;
        }
        else
        {
            var option = new TagSelectionOption(name, true);
            option.PropertyChanged += OnOptionPropertyChanged;
            _options.Add(option);
        }

        _newTagEntry.Text = string.Empty;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var selected = _options
            .Where(option => option.IsSelected && option.Name != AllContactsOption)
            .Select(option => option.Name)
            .ToArray();
        try
        {
            await _onSave(selected);
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private sealed partial class TagSelectionOption(string name, bool isSelected) : ObservableObject
    {
        public string Name { get; } = name;

        [ObservableProperty]
        private bool isSelected = isSelected;
    }
}
