using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using UltimateManager.Infrastructure.Serialization;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.DynamicForms;
using UltimateManager.Infrastructure.Backups;
using UltimateManager.Services;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Backups;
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

            builder.Services.AddSingleton<ISqliteDatabase>(_ => new SQLiteDatabaseCoordinator(Path.Combine(FileSystem.AppDataDirectory, "ultimate-manager.db3")));
            builder.Services.AddSingleton<IClientService, SqliteClientService>();
            builder.Services.AddTransient<IClientDetailsPersistenceService, SqliteClientDetailsPersistenceService>();
            builder.Services.AddSingleton<IClientBackupSnapshotWriter>(_ => new JsonClientBackupSnapshotWriter(
                Path.Combine(FileSystem.AppDataDirectory, "clients-backup.json")));
            builder.Services.AddSingleton<ClientBackupService>();
            builder.Services.AddSingleton<IClientBackupService>(provider => provider.GetRequiredService<ClientBackupService>());
            builder.Services.AddSingleton<IClientBackupSnapshotService>(provider => provider.GetRequiredService<ClientBackupService>());
            builder.Services.AddSingleton<IBackupArchiveWriter, ZipBackupArchiveWriter>();
            builder.Services.AddSingleton<ICompleteBackupSnapshotReader, SqliteCompleteBackupSnapshotReader>();
            builder.Services.AddSingleton<IBackupAttachmentReader, LocalBackupAttachmentReader>();
            builder.Services.AddSingleton<ICompleteBackupService>(provider => new CompleteBackupService(
                provider.GetRequiredService<ICompleteBackupSnapshotReader>(),
                provider.GetRequiredService<IClientBackupSnapshotService>(),
                provider.GetRequiredService<IDynamicFieldValueSerializer>(),
                provider.GetRequiredService<IBackupArchiveWriter>(),
                provider.GetRequiredService<IBackupAttachmentReader>(),
                Path.Combine(FileSystem.AppDataDirectory, "UltimateManager-backup.zip")));
            builder.Services.AddSingleton<IAutomaticBackupService, AutomaticBackupService>();
            builder.Services.AddSingleton<IWorkspaceSettings, PreferencesWorkspaceSettings>();
            builder.Services.AddSingleton<IWorkspaceContext, LocalWorkspaceContext>();
            builder.Services.AddSingleton<SqliteDynamicFormSchemaInitializer>();
            builder.Services.AddSingleton<IDynamicFormQueries, SqliteDynamicFormQueries>();
            builder.Services.AddSingleton<IDynamicFormCommands, SqliteDynamicFormCommands>();
            builder.Services.AddSingleton<IMeetingService, SqliteMeetingService>();
            builder.Services.AddSingleton<IMeetingReminderService, LocalMeetingReminderService>();
            builder.Services.AddSingleton<IDynamicFieldValueSerializer, DynamicFieldValueSerializer>();
            builder.Services.AddSingleton<HttpClient>();
            builder.Services.AddSingleton<IMapProvider, GoogleMapProvider>();
            builder.Services.AddSingleton<IPlaceSearchProvider, GooglePlaceSearchProvider>();
            builder.Services.AddSingleton<IContactImporter, ContactImporter>();
            builder.Services.AddSingleton<AppShell>();

            builder.Services.AddTransient<ClientsPage>();
            builder.Services.AddTransient<AgendaPage>();
            builder.Services.AddTransient<MeetingEditorPage>();
            builder.Services.AddTransient<ToolsPage>();
            builder.Services.AddTransient<ClientDetailsPage>();
            builder.Services.AddTransient<ClientEditPage>();
            builder.Services.AddTransient<ContactImportPage>();
            builder.Services.AddTransient<TemplatesPage>();
            builder.Services.AddTransient<TemplateEditorPage>();

            builder.Services.AddTransient<ClientsViewModel>();
            builder.Services.AddTransient<AgendaViewModel>();
            builder.Services.AddTransient<MeetingEditorViewModel>();
            builder.Services.AddTransient<Func<MeetingEditorViewModel>>(provider =>
                provider.GetRequiredService<MeetingEditorViewModel>);
            builder.Services.AddTransient<ClientDetailsViewModel>();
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
