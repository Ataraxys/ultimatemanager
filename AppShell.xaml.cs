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

            // Create the pages only when their ShellContent is first displayed.
            // In particular, Agenda initialization must not prevent Contacts from opening.
            Items.Add(new ShellContent
            {
                Title = "Contacts",
                Route = "ClientsPage",
                ContentTemplate = new DataTemplate(() => services.GetRequiredService<ClientsPage>())
            });
            Items.Add(new ShellContent
            {
                Title = "Agenda",
                Route = "AgendaPage",
                ContentTemplate = new DataTemplate(() => services.GetRequiredService<AgendaPage>())
            });
        }
    }
}
