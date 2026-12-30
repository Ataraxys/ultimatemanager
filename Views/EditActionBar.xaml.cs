namespace UltimateManager.Views;

public partial class EditActionBar : ContentView
{
    public static readonly BindableProperty IsSaveVisibleProperty =
        BindableProperty.Create(nameof(IsSaveVisible), typeof(bool), typeof(EditActionBar), true);

    public bool IsSaveVisible
    {
        get => (bool)GetValue(IsSaveVisibleProperty);
        set => SetValue(IsSaveVisibleProperty, value);
    }

    public event EventHandler? CancelClicked;
    public event EventHandler? SaveClicked;

    public EditActionBar()
    {
        InitializeComponent();
    }

    private void OnCancelClicked(object? sender, EventArgs e) => CancelClicked?.Invoke(this, e);
    private void OnSaveClicked(object? sender, EventArgs e) => SaveClicked?.Invoke(this, e);
}