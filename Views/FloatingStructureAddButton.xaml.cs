namespace UltimateManager.Views;

public partial class FloatingStructureAddButton : ContentView
{
    public event EventHandler? Clicked;

    public FloatingStructureAddButton() => InitializeComponent();

    private void OnClicked(object? sender, EventArgs e) => Clicked?.Invoke(this, e);
}