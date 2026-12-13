using SQLite;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.DynamicForms;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.SQLiteCoordinatorHarness;

public static class ActiveDynamicFormTemplateMigrationTests
{
    public static async Task LegacyTemplateOwnershipIsPreservedAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "UltimateManagerMigrationTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "migration.db");
        var workspaceId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var clientTemplateId = Guid.NewGuid();

        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        var workspace = new FixedWorkspaceContext(workspaceId);

        await database.ExecuteTransactionAsync(connection =>
        {
            connection.CreateTable<LegacyTemplateFixture>();
            connection.CreateTable<LegacyRecordFixture>();

            connection.Insert(new LegacyTemplateFixture
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                Name = "Fiche client",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            connection.Insert(new LegacyTemplateFixture
            {
                Id = clientTemplateId,
                WorkspaceId = workspaceId,
                Name = $"Fiche de {clientId:N}",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            connection.Insert(new LegacyTemplateFixture
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                Name = "Modèle partagé",
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });

            connection.Insert(new LegacyRecordFixture
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                TemplateId = clientTemplateId,
                ExternalEntityId = clientId,
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        });

        await new SqliteDynamicFormSchemaInitializer(database, workspace).EnsureInitializedAsync();

        async Task<TemplateMigrationAssertionRow> ReadTemplateAsync(string templateName) =>
            await database.ReadAsync(async connection =>
                (await connection.QueryAsync<TemplateMigrationAssertionRow>(
                    "SELECT CAST(OwnerClientId AS TEXT) AS OwnerClientId, IsReusable " +
                    "FROM EntityTemplates WHERE Name = ?", templateName)).Single());

        var clientTemplateName = $"Fiche de {clientId:N}";
        var clientTemplate = await ReadTemplateAsync(clientTemplateName);
        if (!Guid.TryParse(clientTemplate.OwnerClientId, out var migratedOwner) ||
            migratedOwner != clientId || clientTemplate.IsReusable != 0)
            throw new InvalidOperationException("La fiche historique du contact n'a pas récupéré son propriétaire et son statut privé.");

        var legacyGenericTemplate = await ReadTemplateAsync("Fiche client");
        if (legacyGenericTemplate.IsReusable != 0)
            throw new InvalidOperationException("L'ancien modèle « Fiche client » aurait dû être marqué non réutilisable.");

        var reusableTemplate = await ReadTemplateAsync("Modèle partagé");
        if (!string.IsNullOrWhiteSpace(reusableTemplate.OwnerClientId) || reusableTemplate.IsReusable != 1)
            throw new InvalidOperationException(
                $"Le modèle partagé historique a été modifié à tort. OwnerClientId='{reusableTemplate.OwnerClientId ?? "<null>"}', IsReusable={reusableTemplate.IsReusable}.");

        await new SqliteDynamicFormSchemaInitializer(database, workspace).EnsureInitializedAsync();

        var secondPassTemplate = await ReadTemplateAsync(clientTemplateName);
        if (!Guid.TryParse(secondPassTemplate.OwnerClientId, out var secondPassMigratedOwner) ||
            secondPassMigratedOwner != clientId || secondPassTemplate.IsReusable != 0)
            throw new InvalidOperationException("La migration d'appartenance n'est pas idempotente.");

        await database.DisposeAsync();
        Directory.Delete(root, recursive: true);
    }

    private sealed class TemplateMigrationAssertionRow
    {
        public string? OwnerClientId { get; set; }
        public int IsReusable { get; set; }
    }

    [Table("EntityTemplates")]
    public sealed class LegacyTemplateFixture
    {
        [PrimaryKey] public Guid Id { get; set; }
        public Guid WorkspaceId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string EntityType { get; set; } = "Client";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    [Table("EntityRecords")]
    public sealed class LegacyRecordFixture
    {
        [PrimaryKey] public Guid Id { get; set; }
        public Guid WorkspaceId { get; set; }
        public Guid TemplateId { get; set; }
        public Guid ExternalEntityId { get; set; }
        public string EntityType { get; set; } = "Client";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    private sealed class FixedWorkspaceContext(Guid workspaceId) : IWorkspaceContext
    {
        public Guid WorkspaceId { get; } = workspaceId;
        public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
