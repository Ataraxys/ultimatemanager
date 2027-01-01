using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Contacts.Migrations;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;
using UltimateManager.Infrastructure.Persistence.Lists.Migrations;
using UltimateManager.Infrastructure.Persistence.Models;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// The single ordered migration set for the local database. Every schema initializer
/// must use this catalog so no feature observes an incomplete global history.
/// </summary>
public static class SqliteMigrationCatalog
{
    public static IReadOnlyList<ISqliteMigration> Create(IWorkspaceContext workspaceContext)
    {
        ArgumentNullException.ThrowIfNull(workspaceContext);
        return
        [
            new InitialContactSchemaMigration(workspaceContext),
            new DynamicFormsSchemaMigration(),
            new WorkspaceSchemaMigration(),
            new LegacyContactTemplateOwnershipMigration(),
            new MeetingSchemaMigration(),
            new DynamicFormPagesMigration(),
            new StandaloneFieldsMigration(),
            new MeetingReminderMigration(),
            new WhatsAppGroupsMigration(),
            new GenericListsMigration(),
            new ListFieldMappingsMigration(),
            new SourceFieldIdentityMigration(),
            new SystemTemplateRoleIdentityMigration(),
            new WorkspaceTagsMigration()
        ];
    }
}
