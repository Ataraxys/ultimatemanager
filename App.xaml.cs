using MauiApplication = Microsoft.Maui.Controls.Application;

namespace UltimateManager
{
    public partial class App : MauiApplication
    {
        private readonly AppShell _appShell;

        public App(AppShell appShell)
        {
            InitializeComponent();
            _appShell = appShell;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_appShell);
        }
    }
}