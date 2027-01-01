using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Provides a workspace-scoped snapshot of all data required for a complete local backup.
/// Archive serialization and attachment handling remain responsibilities of the host.
/// </summary>
public interface ICompleteBackupSnapshotRepository
{
    Task<CompleteBackupSnapshot> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Persistence-neutral snapshot payload. JSON sections preserve the legacy archive contract;
/// contacts and meetings use canonical Domain models and are mapped by the MAUI compatibility layer.
/// </summary>
public sealed record CompleteBackupSnapshot(
    Guid WorkspaceId,
    string WorkspaceJson,
    IReadOnlyList<ContactBackupSnapshot> Contacts,
    IReadOnlyList<Meeting> Meetings,
    string TemplatesJson,
    string BlocksJson,
    string FieldsJson,
    string RecordsJson,
    string RecordBlocksJson,
    string ValuesJson,
    string BlockTemplatesJson,
    string BlockTemplateFieldsJson,
    IReadOnlyDictionary<Guid, int> FieldTypes,
    string WhatsAppGroupsJson,
    string ContactWhatsAppGroupsJson)
{
    public string ListDefinitionsJson { get; init; } = "[]";
    public string ListTemplatesJson { get; init; } = "[]";
    public string ListRecordSourceLinksJson { get; init; } = "[]";
    public string WorkspaceTagsJson { get; init; } = "[]";
    public string ClientTagsJson { get; init; } = "[]";
}
