using UltimateManager.Domain.Clients;
using UltimateManager.Domain.DynamicForms;
using UltimateManager.Domain.Meetings;

namespace UltimateManager.Application.Backups;

/// <summary>
/// Platform-independent snapshot of the existing ZIP v3 data contract.
/// Property names intentionally mirror the historical persisted entities so the
/// serialized archive remains compatible without leaking SQLite rows into Application.
/// </summary>
public sealed record CompleteBackupSnapshot(
    BackupWorkspaceSnapshot Workspace,
    IReadOnlyList<Client> Clients,
    IReadOnlyList<Meeting> Meetings,
    IReadOnlyList<BackupEntityTemplate> Templates,
    IReadOnlyList<BackupBlockDefinition> Blocks,
    IReadOnlyList<BackupFieldDefinition> Fields,
    IReadOnlyList<BackupEntityRecord> Records,
    IReadOnlyList<BackupBlockInstance> RecordBlocks,
    IReadOnlyList<BackupFieldValue> Values,
    IReadOnlyList<BackupBlockTemplate> BlockTemplates,
    IReadOnlyList<BackupBlockTemplateField> BlockTemplateFields);

public sealed class BackupWorkspaceSnapshot
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid DefaultTemplateId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class BackupEntityTemplate
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? OwnerClientId { get; set; }
    public bool IsReusable { get; set; } = true;
    public bool IsSystem { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupBlockDefinition
{
    public Guid Id { get; set; }
    public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

public sealed class BackupFieldDefinition
{
    public Guid Id { get; set; }
    public Guid LogicalId { get; set; }
    public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public FieldType FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsRequired { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

public sealed class BackupEntityRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupBlockInstance
{
    public Guid Id { get; set; }
    public Guid EntityRecordId { get; set; }
    public Guid BlockDefinitionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

public sealed class BackupFieldValue
{
    public Guid Id { get; set; }
    public Guid EntityRecordId { get; set; }
    public Guid FieldDefinitionId { get; set; }
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupBlockTemplate
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string BlockName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupBlockTemplateField
{
    public Guid Id { get; set; }
    public Guid BlockTemplateId { get; set; }
    public string Label { get; set; } = string.Empty;
    public FieldType FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsRequired { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

/// <summary>Application port for reading a complete, workspace-scoped backup snapshot.</summary>
public interface ICompleteBackupSnapshotReader
{
    Task<CompleteBackupSnapshot> ReadAsync(CancellationToken cancellationToken = default);
}
