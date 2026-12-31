namespace UltimateManager.Views;

public partial class EditActionBar : ContentView
{
    public static readonly BindableProperty ShowAddProperty =
        BindableProperty.Create(nameof(ShowAdd), typeof(bool), typeof(EditActionBar), false);
    public bool ShowAdd { get => (bool)GetValue(ShowAddProperty); set => SetValue(ShowAddProperty, value); }

    public event EventHandler? AddClicked;

    public static readonly BindableProperty IsSaveEnabledProperty =
        BindableProperty.Create(nameof(IsSaveEnabled), typeof(bool), typeof(EditActionBar), true);
    public bool IsSaveEnabled { get => (bool)GetValue(IsSaveEnabledProperty); set => SetValue(IsSaveEnabledProperty, value); }

    public static readonly BindableProperty IsSaveVisibleProperty =
        BindableProperty.Create(nameof(IsSaveVisible), typeof(bool), typeof(EditActionBar), true);
    public static readonly BindableProperty ShowStatusProperty =
        BindableProperty.Create(nameof(ShowStatus), typeof(bool), typeof(EditActionBar), false);
    public static readonly BindableProperty ShowPendingHintProperty =
        BindableProperty.Create(nameof(ShowPendingHint), typeof(bool), typeof(EditActionBar), false);
    public static readonly BindableProperty StatusTextProperty =
        BindableProperty.Create(nameof(StatusText), typeof(string), typeof(EditActionBar), string.Empty);

    public bool IsSaveVisible { get => (bool)GetValue(IsSaveVisibleProperty); set => SetValue(IsSaveVisibleProperty, value); }
    public bool ShowStatus { get => (bool)GetValue(ShowStatusProperty); set => SetValue(ShowStatusProperty, value); }
    public bool ShowPendingHint { get => (bool)GetValue(ShowPendingHintProperty); set => SetValue(ShowPendingHintProperty, value); }
    public string StatusText { get => (string)GetValue(StatusTextProperty); set => SetValue(StatusTextProperty, value); }

    public event EventHandler? CancelClicked;
    public event EventHandler? SaveClicked;

    public EditActionBar() => InitializeComponent();

    private void OnAddClicked(object? sender, EventArgs e) => AddClicked?.Invoke(this, e);
    private void OnCancelClicked(object? sender, EventArgs e) => CancelClicked?.Invoke(this, e);
    private void OnSaveClicked(object? sender, EventArgs e) => SaveClicked?.Invoke(this, e);
}