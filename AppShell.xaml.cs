using UltimateManager.Views;
using Microsoft.Extensions.DependencyInjection;
using UltimateManager.Services;

namespace UltimateManager
{
    public partial class AppShell : Shell
    {
        public IServiceProvider Services { get; }

        public AppShell(ClientsPage clientsPage, AgendaPage agendaPage, IServiceProvider services)
        {
            InitializeComponent();
            Services = services;
            Routing.RegisterRoute("MeetingEditorPage", typeof(MeetingEditorPage));
            Routing.RegisterRoute("ClientDetailsPage", typeof(ClientDetailsPage));
            Routing.RegisterRoute("ClientEditPage", typeof(ClientEditPage));
            Routing.RegisterRoute("ContactImportPage", typeof(ContactImportPage));
            Routing.RegisterRoute("ToolsPage", typeof(ToolsPage));
            Routing.RegisterRoute("TemplatesPage", typeof(TemplatesPage));
            Routing.RegisterRoute("TemplateEditorPage", typeof(TemplateEditorPage));
            Items.Add(new ShellContent
            {
                Title = "Contacts",
                Icon = "contacts.svg",
                Route = "ClientsPage",
                Content = clientsPage
            });
            Items.Add(new ShellContent
            {
                Title = "Agenda",
                Icon = "calendar.svg",
                Route = "AgendaPage",
                Content = agendaPage
            });
        }
    }
}
