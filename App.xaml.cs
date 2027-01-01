namespace UltimateManager
{
    public partial class App : Microsoft.Maui.Controls.Application
    {
        private readonly AppShell _appShell;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            UserAppTheme = AppTheme.Light;

            _appShell = services.GetRequiredService<AppShell>();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_appShell);
        }
    }
}