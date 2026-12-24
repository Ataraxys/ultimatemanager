using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class ListDisplayEditorPage : ContentPage, IQueryAttributable
{
    private readonly ListDisplayEditorViewModel _viewModel;
    private Guid _contactId;
    private Guid _loadedContactId;

    public ListDisplayEditorPage(ListDisplayEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("contactId", out var value) &&
            Guid.TryParse(value?.ToString(), out var contactId))
            _contactId = contactId;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_contactId == Guid.Empty || _loadedContactId == _contactId)
            return;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            await _viewModel.LoadAsync(_contactId);
            _loadedContactId = _contactId;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Configuration indisponible", exception.Message, "OK");
        }
    }

    private void OnMoveColumnUpClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ListDisplayFieldItem item })
            _viewModel.MoveField(item.FieldDefinitionId, -1);
    }

    private void OnMoveColumnDownClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ListDisplayFieldItem item })
            _viewModel.MoveField(item.FieldDefinitionId, 1);
    }

    private async void OnApplyTemplateClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ApplySelectedTemplateAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modèle impossible à appliquer", exception.Message, "OK");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.SaveAsync();
            await DisplayAlertAsync("Affichage enregistré", _viewModel.StatusMessage, "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private void OnToggleCriteriaClicked(object? sender, EventArgs e)
    {
        _viewModel.IsCriteriaExpanded = !_viewModel.IsCriteriaExpanded;
    }

    private async void OnEditRecordTemplateClicked(object? sender, EventArgs e)
    {
        if (_viewModel.RecordTemplateId == Guid.Empty)
            return;

        _loadedContactId = Guid.Empty;
        await Shell.Current.GoToAsync($"TemplateEditorPage?id={_viewModel.RecordTemplateId}");
    }
}
