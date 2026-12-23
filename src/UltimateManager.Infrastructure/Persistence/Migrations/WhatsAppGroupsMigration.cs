using SQLite;
using UltimateManager.Infrastructure.Persistence.WhatsApp;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>Creates workspace-scoped WhatsApp groups and many-to-many contact associations.</summary>
internal sealed class WhatsAppGroupsMigration : ISqliteMigration
{
    public int Version => 9;
    public string Name => "Add workspace WhatsApp groups and contact associations";

    public void Apply(SQLiteConnection connection)
    {
        connection.CreateTable<WhatsAppGroupRow>();
        connection.CreateTable<ContactWhatsAppGroupRow>();
        connection.Execute("CREATE UNIQUE INDEX IF NOT EXISTS IX_WhatsAppGroups_WorkspaceId_Name ON WhatsAppGroups (WorkspaceId, Name)");
        connection.Execute("CREATE UNIQUE INDEX IF NOT EXISTS IX_ContactWhatsAppGroups_Workspace_Group_Contact ON ContactWhatsAppGroups (WorkspaceId, GroupId, ContactId)");
        connection.Execute("CREATE INDEX IF NOT EXISTS IX_ContactWhatsAppGroups_Workspace_Contact ON ContactWhatsAppGroups (WorkspaceId, ContactId)");
    }
}