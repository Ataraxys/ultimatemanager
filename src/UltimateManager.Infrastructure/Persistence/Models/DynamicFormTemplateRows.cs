using SQLite;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Infrastructure.Persistence.Models;

[Table("EntityTemplates")]
internal sealed class DynamicFormTemplateRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public Guid? OwnerEntityId { get; set; }
    public string OwnerEntityType { get; set; } = string.Empty;
    public bool IsReusable { get; set; }
    public bool IsSystem { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Entity";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockDefinitions")]
internal sealed class DynamicFormBlockRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[Table("FieldDefinitions")]
internal sealed class DynamicFormFieldRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public FieldType FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

[Table("EntityRecords")]
internal sealed class DynamicFormEntityRecordRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
}
