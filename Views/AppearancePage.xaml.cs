namespace UltimateManager.Views;

public partial class AppearancePage : ContentPage
{
    private readonly UltimateManager.ViewModels.AppearanceViewModel _viewModel;

    public AppearancePage(UltimateManager.ViewModels.AppearanceViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnTagColorSelected(object sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not int colorIndex)
            return;
        Element? current = button;
        while (current is not null && current.BindingContext is not UltimateManager.Domain.Entities.WorkspaceTag)
            current = current.Parent;
        if (current?.BindingContext is not UltimateManager.Domain.Entities.WorkspaceTag tag)
            return;
        await _viewModel.SetTagColorAsync(tag.Id, colorIndex);
    }
}
