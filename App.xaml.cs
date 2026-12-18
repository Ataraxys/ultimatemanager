namespace UltimateManager
{
    public partial class App : Microsoft.Maui.Controls.Application
    {
        public static IServiceProvider Services { get; private set; } = null!;

        private AppShell _appShell = null!;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            Services = services;
            var themeService = services.GetRequiredService<UltimateManager.Services.ThemeService>();
            themeService.ThemeChanged += (_, _) =>
            {
                var window = Windows.FirstOrDefault();
                if (window is null) return;
                _appShell = services.GetRequiredService<AppShell>();
                window.Page = _appShell;
            };
            themeService.ApplySavedTheme();
            _appShell = services.GetRequiredService<AppShell>();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_appShell);
        }
    }
}