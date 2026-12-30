namespace UltimateManager.Views;

public partial class FloatingStructureAddButton : ContentView
{
    public static readonly BindableProperty DescriptionProperty =
        BindableProperty.Create(nameof(Description), typeof(string), typeof(FloatingStructureAddButton),
            "Ajouter un élément");

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public event EventHandler? Clicked;

    public FloatingStructureAddButton() => InitializeComponent();

    private void OnClicked(object? sender, EventArgs e) => Clicked?.Invoke(this, e);
}