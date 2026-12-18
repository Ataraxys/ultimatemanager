using UltimateManager.Views;
using Microsoft.Extensions.DependencyInjection;
using UltimateManager.Services;

namespace UltimateManager
{
    public partial class AppShell : Shell
    {
        private static bool _routesRegistered;

        public IServiceProvider Services { get; }

        public AppShell(IServiceProvider services)
        {
            InitializeComponent();

            Services = services;
            FlyoutBehavior = FlyoutBehavior.Flyout;

            RegisterRoutes();

            // ShellContent must be hosted by FlyoutItem to create actual
            // hamburger-menu destinations. Root ShellContent is implicit tabs.
            Items.Add(new FlyoutItem
            {
                Title = "Contacts",
                Route = "Contacts",
                Items =
                {
                    new ShellContent
                    {
                        Title = "Contacts",
                        Route = "ClientsPage",
                        ContentTemplate = new DataTemplate(
                            () => services.GetRequiredService<ClientsPage>())
                    }
                }
            });

            Items.Add(new FlyoutItem
            {
                Title = "Agenda",
                Route = "Agenda",
                Items =
                {
                    new ShellContent
                    {
                        Title = "Agenda",
                        Route = "AgendaPage",
                        ContentTemplate = new DataTemplate(
                            () => services.GetRequiredService<AgendaPage>())
                    }
                }
            });
        }

        private static void RegisterRoutes()
        {
            if (_routesRegistered)
                return;

            Routing.RegisterRoute("MeetingEditorPage", typeof(MeetingEditorPage));
            Routing.RegisterRoute("ClientDetailsPage", typeof(ClientDetailsPage));
            Routing.RegisterRoute("ClientEditPage", typeof(ClientEditPage));
            Routing.RegisterRoute("ContactImportPage", typeof(ContactImportPage));
            Routing.RegisterRoute("ToolsPage", typeof(ToolsPage));
            Routing.RegisterRoute("AppearancePage", typeof(AppearancePage));
            Routing.RegisterRoute("TemplatesPage", typeof(TemplatesPage));
            Routing.RegisterRoute("TemplateEditorPage", typeof(TemplateEditorPage));

            _routesRegistered = true;
        }
    }
}
