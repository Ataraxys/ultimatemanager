using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Plugin.LocalNotification;
using UltimateManager.Services;
using UltimateManager.Application.Abstractions;
using UltimateManager.Application.UseCases;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.Meetings;
using UltimateManager.Infrastructure.Persistence.Lists;
using UltimateManager.Infrastructure.Persistence.Lists.Sources;
using UltimateManager.ViewModels;
using UltimateManager.Views;

namespace UltimateManager
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiMaps()
                .UseLocalNotification()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            builder.Services.AddSingleton<ISqliteDatabase>(_ => new SQLiteDatabaseCoordinator(
                Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")));
            builder.Services.AddSingleton<IClientService, SqliteClientService>();
            builder.Services.AddTransient<IClientDetailsPersistenceService, SqliteClientDetailsPersistenceService>();
            builder.Services.AddSingleton<IClientBackupService, ClientBackupService>();
            builder.Services.AddSingleton<ICompleteBackupService>(services => new CompleteBackupService(
                services.GetRequiredService<ICompleteBackupSnapshotRepository>(),
                services.GetRequiredService<IClientBackupService>(),
                services.GetRequiredService<DynamicFieldValueSerializer>()));
            builder.Services.AddSingleton<IAutomaticBackupService, AutomaticBackupService>();
            builder.Services.AddSingleton<IWorkspaceSelectionStore, MauiWorkspaceSelectionStore>();
            builder.Services.AddSingleton<IWorkspaceContext, SqliteLocalWorkspaceContext>();
            builder.Services.AddSingleton<IContactSchemaInitializer, SqliteContactSchemaInitializer>();
            builder.Services.AddSingleton<ContactDirectory>();
            builder.Services.AddSingleton<IContactRepository, SqliteContactRepository>();
            builder.Services.AddSingleton<IWorkspaceTagCatalog, SqliteWorkspaceTagCatalog>();
            builder.Services.AddSingleton<ICompleteBackupSnapshotRepository, SqliteCompleteBackupSnapshotRepository>();
            builder.Services.AddSingleton<IContactDeletionRepository, SqliteContactDeletionRepository>();
            builder.Services.AddSingleton<IContactBackupRepository, SqliteContactBackupRepository>();
            builder.Services.AddSingleton<IContactDynamicFormBootstrapper, SqliteContactDynamicFormBootstrapper>();
            builder.Services.AddSingleton<IContactDynamicFormRepository, SqliteContactDynamicFormRepository>();
            builder.Services.AddSingleton<IContactDraftRepository, SqliteContactDraftRepository>();
            builder.Services.AddSingleton<IContactTemplateRepository, SqliteContactTemplateRepository>();
            builder.Services.AddSingleton<IContactTemplateDistributionRepository, SqliteContactTemplateDistributionRepository>();
            builder.Services.AddSingleton<IContactTemplateProvisioningRepository, SqliteContactTemplateProvisioningRepository>();
            builder.Services.AddSingleton<IClientBackupOrchestrator, SqliteClientBackupOrchestrator>();
            builder.Services.AddSingleton<IContactDetailsRepository, SqliteContactDetailsRepository>();
            builder.Services.AddSingleton<SaveContactDetails>();
            builder.Services.AddSingleton<CreateContactWithDraft>();
            builder.Services.AddSingleton<EnsurePrivateContactTemplate>();
            builder.Services.AddSingleton<SaveReusableContactTemplate>();
            builder.Services.AddSingleton<ApplyReusableContactTemplate>();
            builder.Services.AddSingleton<SqliteDynamicFormTemplateCatalog>();
            builder.Services.AddSingleton<IDynamicFormTemplateCatalog>(services => services.GetRequiredService<SqliteDynamicFormTemplateCatalog>());
            builder.Services.AddSingleton<IDynamicFormTemplateRepository, SqliteDynamicFormTemplateRepository>();
            builder.Services.AddSingleton<IDynamicFormStructureRepository, SqliteDynamicFormStructureRepository>();
            builder.Services.AddSingleton<IDynamicFormBlockTemplateRepository, SqliteDynamicFormBlockTemplateRepository>();
            builder.Services.AddSingleton<IDynamicFormRecordRepository, SqliteDynamicFormRecordRepository>();
            builder.Services.AddSingleton<IListRepository, SqliteListRepository>();
            builder.Services.AddSingleton<IListDataSourceProvider, AgendaListDataSourceProvider>();
            builder.Services.AddSingleton<IListSynchronizationService, ListSynchronizationService>();
            builder.Services.AddSingleton<IListPresetService, AgendaListPresetService>();
            builder.Services.AddSingleton<SqliteDynamicFormService>(services => new SqliteDynamicFormService(
                services.GetRequiredService<IContactSchemaInitializer>(),
                services.GetRequiredService<IDynamicFormTemplateCatalog>(),
                services.GetRequiredService<IDynamicFormTemplateRepository>(),
                services.GetRequiredService<IDynamicFormStructureRepository>(),
                services.GetRequiredService<IDynamicFormBlockTemplateRepository>(),
                services.GetRequiredService<IDynamicFormRecordRepository>()));
            builder.Services.AddSingleton<IDynamicFormQueryService>(services => services.GetRequiredService<SqliteDynamicFormService>());
            builder.Services.AddSingleton<SqliteClientDynamicFormService>(services => new SqliteClientDynamicFormService(
                services.GetRequiredService<SqliteDynamicFormService>(),
                services.GetRequiredService<IWorkspaceContext>(),
                services.GetRequiredService<IContactDynamicFormBootstrapper>(),
                services.GetRequiredService<CreateContactWithDraft>(),
                services.GetRequiredService<EnsurePrivateContactTemplate>(),
                services.GetRequiredService<SaveReusableContactTemplate>(),
                services.GetRequiredService<ApplyReusableContactTemplate>()));
            builder.Services.AddSingleton<IClientDynamicFormCreationService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IClientDynamicFormQueryService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IClientDynamicFormEditingService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IClientDynamicRecordEditingService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IClientTemplateCatalogManagementService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IClientTemplateAssignmentService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IDynamicFormTemplateEditorService>(services => services.GetRequiredService<SqliteClientDynamicFormService>());
            builder.Services.AddSingleton<IDynamicFormRecordService>(services => services.GetRequiredService<SqliteDynamicFormService>());
            builder.Services.AddSingleton<IMeetingRepository, SqliteMeetingRepository>();
            builder.Services.AddSingleton<IMeetingService, SqliteMeetingService>();
            builder.Services.AddSingleton<IMeetingReminderService, MeetingReminderService>();
            builder.Services.AddSingleton<DynamicFieldValueSerializer>();
            builder.Services.AddSingleton(_ => new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(20)
            });
            builder.Services.AddSingleton<IMapProvider, GoogleMapProvider>();
            builder.Services.AddSingleton<IPlaceSearchProvider, GooglePlaceSearchProvider>();
            builder.Services.AddSingleton<IContactImporter, ContactImporter>();
            builder.Services.AddTransient<AppShell>();

            builder.Services.AddTransient<ClientsPage>();
            builder.Services.AddTransient<AgendaPage>();
            builder.Services.AddSingleton<MeetingEditorPageFactory>();
            builder.Services.AddSingleton<TemplateClientSelectionPageFactory>();
            builder.Services.AddTransient<MeetingEditorPage>();
            builder.Services.AddTransient<ToolsPage>();
            builder.Services.AddTransient<AppearancePage>();
            builder.Services.AddTransient<ClientDetailsPage>();
            builder.Services.AddTransient<AgendaHistoryPage>();
            builder.Services.AddTransient<AgendaHistoryDetailPage>();
            builder.Services.AddTransient<ListDisplayEditorPage>();
            builder.Services.AddTransient<ClientEditPage>();
            builder.Services.AddTransient<Func<ClientEditPage>>(services => () => services.GetRequiredService<ClientEditPage>());
            builder.Services.AddTransient<ContactImportPage>();
            builder.Services.AddTransient<TemplatesPage>();
            builder.Services.AddTransient<TemplateEditorPage>();

            builder.Services.AddTransient<ClientsViewModel>();
            builder.Services.AddTransient<AppearanceViewModel>();
            builder.Services.AddTransient<AgendaViewModel>();
            builder.Services.AddTransient<MeetingEditorViewModel>();
            builder.Services.AddTransient<ClientDetailsViewModel>();
            builder.Services.AddTransient<AgendaHistoryViewModel>();
            builder.Services.AddTransient<IAgendaHistoryPreviewService>(services =>
                services.GetRequiredService<AgendaHistoryViewModel>());
            builder.Services.AddTransient<ListDisplayEditorViewModel>();
            builder.Services.AddTransient<ClientEditViewModel>();
            builder.Services.AddTransient<TemplatesViewModel>();
            builder.Services.AddTransient<TemplateEditorViewModel>();
            builder.Services.AddTransient<ClientDynamicRecordViewModel>();

#if DEBUG
    		builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
