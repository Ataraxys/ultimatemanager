using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Lists.Rows;

[Table("ListDefinitions")]
internal sealed class ListDefinitionRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? DataSourceKey { get; set; }
    public string CriteriaJson { get; set; } = "{}";
    [Indexed] public Guid RecordTemplateId { get; set; }
    public string DisplayDefinitionJson { get; set; } = "{\"Version\":1,\"Columns\":[]}";
    public string FieldMappingsJson { get; set; } = "[]";
    [Indexed] public Guid? SavedTemplateId { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("ListTemplates")]
internal sealed class ListTemplateRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? DataSourceKey { get; set; }
    public string CriteriaJson { get; set; } = "{}";
    [Indexed] public Guid RecordTemplateId { get; set; }
    public string DisplayDefinitionJson { get; set; } = "{\"Version\":1,\"Columns\":[]}";
    public string FieldMappingsJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("ListRecordSourceLinks")]
internal sealed class ListRecordSourceLinkRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid ListDefinitionId { get; set; }
    public string DataSourceKey { get; set; } = string.Empty;
    public string SourceOccurrenceId { get; set; } = string.Empty;
    [Indexed] public Guid EntityRecordId { get; set; }
    public bool IsInCriteria { get; set; } = true;
    public bool SourceMissing { get; set; }
    public DateTime LastSynchronizedAt { get; set; }
}
