using SQLite;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

[Table("EntityTemplates")]
internal sealed class EntityTemplateRow
{
    public EntityTemplateRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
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

[Table("BlockDefinitions")]
internal sealed class BlockDefinitionRow
{
    public BlockDefinitionRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SystemRole { get; set; }
    public int DisplayOrder { get; set; }
}

[Table("FieldDefinitions")]
internal sealed class FieldDefinitionRow
{
    public FieldDefinitionRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid? BlockDefinitionId { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    [Indexed] public Guid? SourceFieldDefinitionId { get; set; }
    public string? SystemRole { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

[Table("EntityRecords")]
internal sealed class EntityRecordRow
{
    public EntityRecordRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    [Indexed] public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockInstances")]
internal sealed class BlockInstanceRow
{
    public BlockInstanceRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid EntityRecordId { get; set; }
    [Indexed] public Guid BlockDefinitionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[Table("FieldValues")]
internal sealed class FieldValueRow
{
    public FieldValueRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid EntityRecordId { get; set; }
    [Indexed] public Guid FieldDefinitionId { get; set; }
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockTemplates")]
internal sealed class BlockTemplateRow
{
    public BlockTemplateRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string BlockName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockTemplateFields")]
internal sealed class BlockTemplateFieldRow
{
    public BlockTemplateFieldRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid BlockTemplateId { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}
