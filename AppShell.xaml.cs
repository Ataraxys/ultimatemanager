using UltimateManager.Views;
using Microsoft.Extensions.DependencyInjection;
using UltimateManager.Services;

namespace UltimateManager
{
    public partial class AppShell : Shell
    {
        private static bool _routesRegistered;
        public IServiceProvider Services { get; }

        public AppShell(ClientsPage clientsPage, AgendaPage agendaPage, IServiceProvider services)
        {
            InitializeComponent();
            Services = services;
            FlyoutBehavior = FlyoutBehavior.Flyout;

            if (!_routesRegistered)
            {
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

            // Keep the original compact hamburger navigation: the user opens
            // the menu from the top-left corner to switch between main sections.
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
                        Content = clientsPage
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
                        Content = agendaPage
                    }
                }
            });
        }
    }
}
