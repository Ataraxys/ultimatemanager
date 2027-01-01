namespace UltimateManager.Models.Backup;

// These types define the version-2 ZIP payload. They intentionally contain no SQLite
// attributes and must remain JSON-compatible with the historical backup contract.
public sealed class BackupArchiveWorkspace
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid DefaultTemplateId { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Version-5 backup representation of a Workspace-owned tag definition.</summary>
public sealed class BackupArchiveWorkspaceTag
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ColorIndex { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Version-5 backup representation of a stable contact/tag relation.</summary>
public sealed class BackupArchiveClientTag
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid ClientId { get; set; }
    public Guid TagId { get; set; }
    public int DisplayOrder { get; set; }
}

public sealed class BackupArchiveEntityTemplate
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? OwnerEntityId { get; set; }
    public string OwnerEntityType { get; set; } = string.Empty;
    public bool IsReusable { get; set; } = true;
    public bool IsSystem { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Entity";
    public string PageLayoutJson { get; set; } = "{\"Pages\":[{\"Id\":\"00000000-0000-0000-0000-000000000001\",\"Title\":\"Général\",\"DisplayOrder\":0,\"Items\":[]}]}";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupArchiveBlockDefinition
{
    public Guid Id { get; set; }
    public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SystemRole { get; set; }
    public int DisplayOrder { get; set; }
}

public sealed class BackupArchiveFieldDefinition
{
    public Guid Id { get; set; }
    public Guid? BlockDefinitionId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid? SourceFieldDefinitionId { get; set; }
    public string? SystemRole { get; set; }
    public string Label { get; set; } = string.Empty;
    // The historical archive stores the enum as its underlying numeric value.
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

public sealed class BackupArchiveEntityRecord
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupArchiveBlockInstance
{
    public Guid Id { get; set; }
    public Guid EntityRecordId { get; set; }
    public Guid BlockDefinitionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

public sealed class BackupArchiveFieldValue
{
    public Guid Id { get; set; }
    public Guid EntityRecordId { get; set; }
    public Guid FieldDefinitionId { get; set; }
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupArchiveBlockTemplate
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string BlockName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class BackupArchiveBlockTemplateField
{
    public Guid Id { get; set; }
    public Guid BlockTemplateId { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

/// <summary>Version-3 backup representation of a WhatsApp group.</summary>
public sealed class BackupArchiveWhatsAppGroup
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InviteUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Version-3 backup representation of a contact/group association.</summary>
public sealed class BackupArchiveContactWhatsAppGroup
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid GroupId { get; set; }
    public Guid ContactId { get; set; }
    public DateTime CreatedAt { get; set; }
}
