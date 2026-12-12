using SQLite;
using UltimateManager.Domain.DynamicForms;

namespace UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

[Table("EntityTemplates")]
public sealed class DynamicTemplateRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public Guid? OwnerClientId { get; set; }
    public bool IsReusable { get; set; } = true;
    public bool IsSystem { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockDefinitions")]
public sealed class DynamicBlockRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[Table("FieldDefinitions")]
public sealed class DynamicFieldRow
{
    [PrimaryKey] public Guid Id { get; set; }
    public Guid LogicalId { get; set; }
    [Indexed] public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public FieldType FieldType { get; set; }
    public int DisplayOrder { get; set; }
    // Legacy storage compatibility only. Not part of the application/domain contract.
    public bool IsRequired { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

[Table("EntityRecords")]
public sealed class DynamicRecordRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    [Indexed] public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockInstances")]
public sealed class DynamicBlockInstanceRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid EntityRecordId { get; set; }
    [Indexed] public Guid BlockDefinitionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[Table("FieldValues")]
public sealed class DynamicFieldValueRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid EntityRecordId { get; set; }
    [Indexed] public Guid FieldDefinitionId { get; set; }
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockTemplates")]
public sealed class DynamicBlockTemplateRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string BlockName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockTemplateFields")]
public sealed class DynamicBlockTemplateFieldRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid BlockTemplateId { get; set; }
    public string Label { get; set; } = string.Empty;
    public FieldType FieldType { get; set; }
    public int DisplayOrder { get; set; }
    // Legacy storage compatibility only; deliberately not exposed by Application DTOs.
    public bool IsRequired { get; set; }
    public string OptionsJson { get; set; } = "[]";
}
