using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Repairs only a missing template parent for a Contact record, preserving the original
/// record/template identifiers and all surviving child rows.
/// </summary>
public sealed class SqliteContactDynamicFormRepository : IContactDynamicFormRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDynamicFormRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task EnsureRecordTemplateExistsAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        if (recordId == Guid.Empty)
            throw new ArgumentException("L’identifiant de la fiche est requis.", nameof(recordId));

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<EntityRecordRow>(recordId);
            if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId ||
                !string.Equals(record.EntityType, "Client", StringComparison.Ordinal))
                throw new InvalidOperationException("La fiche client n’existe plus dans cet espace de travail ou ne correspond pas à un Client.");

            if (record.TemplateId == Guid.Empty)
                throw new InvalidOperationException("La fiche client ne contient pas d’identifiant de template valide.");

            var template = connection.Find<EntityTemplateRow>(record.TemplateId);
            if (template is not null)
            {
                if (template.WorkspaceId != record.WorkspaceId ||
                    !string.Equals(template.EntityType, "Client", StringComparison.Ordinal))
                    throw new InvalidOperationException("Le template associé à cette fiche appartient à un autre espace de travail ou ne correspond pas au périmètre Client.");
                return;
            }

            var now = DateTime.UtcNow;
            connection.Insert(new EntityTemplateRow
            {
                Id = record.TemplateId,
                WorkspaceId = record.WorkspaceId,
                OwnerEntityId = record.ExternalEntityId == Guid.Empty ? null : record.ExternalEntityId,
                OwnerEntityType = record.ExternalEntityId == Guid.Empty ? string.Empty : "Client",
                IsReusable = false,
                Name = $"Fiche de {record.ExternalEntityId:N}",
                EntityType = string.IsNullOrWhiteSpace(record.EntityType) ? "Client" : record.EntityType,
                CreatedAt = record.CreatedAt == default ? now : record.CreatedAt,
                UpdatedAt = now
            });
        }, cancellationToken);
    }
}
