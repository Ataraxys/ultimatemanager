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

        private void OnContactsSelected(object? sender, EventArgs e)
        {
            NavigateTo(ContactsItem);
        }

        private void OnAgendaSelected(object? sender, EventArgs e)
        {
            NavigateTo(AgendaItem);
        }

        private async void OnToolsSelected(object? sender, EventArgs e)
        {
            FlyoutIsPresented = false;
            await GoToAsync(nameof(ToolsPage));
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

            Routing.RegisterRoute(nameof(MeetingEditorPage), typeof(MeetingEditorPage));
            Routing.RegisterRoute(nameof(AgendaHistoryPage), typeof(AgendaHistoryPage));
            Routing.RegisterRoute(nameof(AgendaHistoryDetailPage), typeof(AgendaHistoryDetailPage));
            Routing.RegisterRoute(nameof(ListDisplayEditorPage), typeof(ListDisplayEditorPage));
            Routing.RegisterRoute(nameof(ClientDetailsPage), typeof(ClientDetailsPage));
            Routing.RegisterRoute(nameof(ClientEditPage), typeof(ClientEditPage));
            Routing.RegisterRoute(nameof(ContactImportPage), typeof(ContactImportPage));
            Routing.RegisterRoute(nameof(ToolsPage), typeof(ToolsPage));
            Routing.RegisterRoute(nameof(AppearancePage), typeof(AppearancePage));
            Routing.RegisterRoute(nameof(TemplatesPage), typeof(TemplatesPage));
            Routing.RegisterRoute(nameof(TemplateEditorPage), typeof(TemplateEditorPage));

            _routesRegistered = true;
        }
    }
}
