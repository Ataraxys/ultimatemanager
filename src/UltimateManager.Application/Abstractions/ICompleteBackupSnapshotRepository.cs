using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Provides a workspace-scoped, consistent read model for a complete local backup.
/// Archive serialization and attachment handling remain responsibilities of the host.
/// </summary>
public interface ICompleteBackupSnapshotRepository
{
    Task<CompleteBackupSnapshot> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Persistence-neutral snapshot payload. JSON sections preserve the legacy archive contract;
/// contacts use the canonical Domain model and are mapped by the MAUI compatibility layer.
/// </summary>
public sealed record CompleteBackupSnapshot(
    Guid WorkspaceId,
    string WorkspaceJson,
    IReadOnlyList<Contact> Contacts,
    string TemplatesJson,
    string BlocksJson,
    string FieldsJson,
    string RecordsJson,
    string RecordBlocksJson,
    string ValuesJson,
    string BlockTemplatesJson,
    string BlockTemplateFieldsJson,
    IReadOnlyDictionary<Guid, int> FieldTypes);
