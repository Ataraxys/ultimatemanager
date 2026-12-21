namespace UltimateManager
{
    public partial class App : Microsoft.Maui.Controls.Application
    {
        public static IServiceProvider Services { get; private set; } = null!;

        private readonly AppShell _appShell;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            Services = services;

            // Apply the saved palette before creating the Shell. ThemeService updates
            // application resources in place, so changing themes must not recreate
            // the navigation root or discard the current navigation state.
            var themeService = services.GetRequiredService<UltimateManager.Services.ThemeService>();
            themeService.ApplySavedTheme();

            _appShell = services.GetRequiredService<AppShell>();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_appShell);
        }
    }
}