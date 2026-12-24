namespace UltimateManager.Views;

public partial class AppearancePage : ContentPage
{
    private readonly UltimateManager.Services.ThemeService _themeService;
    public AppearancePage(UltimateManager.Services.ThemeService themeService)
    {
        InitializeComponent();
        _themeService=themeService;
        UpdateSelectedTheme();
    }
    private void OnThemeSelected(object? sender,EventArgs e)
    {
        if(sender is not Button button || button.CommandParameter is not string theme) return;
        _themeService.Apply(theme);
        UpdateSelectedTheme();
    }
    private void UpdateSelectedTheme()
    {
        NeonButton.Text=_themeService.CurrentTheme=="neon"?"✓ Thème actif":"Activer Neon";
        AtlanticButton.Text=_themeService.CurrentTheme=="atlantic"?"✓ Thème actif":"Activer Atlantic";
        NatureButton.Text=_themeService.CurrentTheme=="nature"?"✓ Thème actif":"Activer Nature";
    }
}