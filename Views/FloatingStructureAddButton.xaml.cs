using System.Windows.Input;

namespace UltimateManager.Views;

public partial class FloatingStructureAddButton : ContentView
{
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(FloatingStructureAddButton));

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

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

    private void OnClicked(object? sender, EventArgs e)
    {
        if (Command?.CanExecute(null) == true)
            Command.Execute(null);
        Clicked?.Invoke(this, e);
    }
}