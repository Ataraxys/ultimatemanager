using UltimateManager.Views;
using Microsoft.Extensions.DependencyInjection;

namespace UltimateManager
{
    public partial class AppShell : Shell
    {
        private static bool _routesRegistered;

        public AppShell(IServiceProvider services)
        {
            InitializeComponent();

            // Resolve root pages lazily through DI; keep navigation structure in XAML.
            ContactsContent.ContentTemplate =
                new DataTemplate(() => services.GetRequiredService<ClientsPage>());

            CurrentItem = ContactsItem;

            AgendaContent.ContentTemplate =
                new DataTemplate(() => services.GetRequiredService<AgendaPage>());

            RegisterRoutes();
        }

        private void OnContactsSelected(object sender, EventArgs e)
        {
            NavigateTo(ContactsItem);
        }

        private void OnAgendaSelected(object sender, EventArgs e)
        {
            NavigateTo(AgendaItem);
        }

        private async void OnToolsSelected(object sender, EventArgs e)
        {
            FlyoutIsPresented = false;
            await Shell.Current.GoToAsync("ToolsPage");
        }

        private void NavigateTo(FlyoutItem destination)
        {
            CurrentItem = destination;
            FlyoutIsPresented = false;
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
