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
                Id = Guid.NewGuid(),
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
                TemplateId = connection.Table<LegacyTemplateFixture>()
                    .First(item => item.Name == $"Fiche de {clientId:N}").Id,
                ExternalEntityId = clientId,
                EntityType = "Client",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        });

        await new SqliteDynamicFormSchemaInitializer(database, workspace).EnsureInitializedAsync();

        async Task<string?> ReadOwnerAsync(string templateName) =>
            await database.ReadAsync(connection => connection.ExecuteScalarAsync<string?>(
                "SELECT OwnerClientId FROM EntityTemplates WHERE Name = ?", templateName));

        async Task<int> ReadReusableAsync(string templateName) =>
            await database.ReadAsync(connection => connection.ExecuteScalarAsync<int>(
                "SELECT IsReusable FROM EntityTemplates WHERE Name = ?", templateName));

        var clientTemplateName = $"Fiche de {clientId:N}";
        var clientOwner = await ReadOwnerAsync(clientTemplateName);
        if (!Guid.TryParse(clientOwner, out var migratedOwner) || migratedOwner != clientId ||
            await ReadReusableAsync(clientTemplateName) != 0)
            throw new InvalidOperationException("La fiche historique du contact n'a pas récupéré son propriétaire et son statut privé.");
        if (await ReadReusableAsync("Fiche client") != 0)
            throw new InvalidOperationException("L'ancien modèle « Fiche client » aurait dû être marqué non réutilisable.");
        if (await ReadOwnerAsync("Modèle partagé") is not null ||
            await ReadReusableAsync("Modèle partagé") != 1)
            throw new InvalidOperationException("Le modèle partagé historique a été modifié à tort.");

        await new SqliteDynamicFormSchemaInitializer(database, workspace).EnsureInitializedAsync();

        var secondPassOwner = await ReadOwnerAsync(clientTemplateName);
        if (!Guid.TryParse(secondPassOwner, out var secondPassMigratedOwner) ||
            secondPassMigratedOwner != clientId ||
            await ReadReusableAsync(clientTemplateName) != 0)
            throw new InvalidOperationException("La migration d'appartenance n'est pas idempotente.");

        await database.DisposeAsync();
        Directory.Delete(root, recursive: true);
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
