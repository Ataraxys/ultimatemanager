namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Workspace-scoped persistence port for reusable lists, optional saved list templates,
/// and stable links between generated list records and their source occurrences.
/// </summary>
public interface IListRepository
{
    Task<IReadOnlyList<ListDefinition>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ListDefinition?> GetByIdAsync(Guid listId, CancellationToken cancellationToken = default);
    Task<ListDefinition> SaveAsync(ListDefinition definition, CancellationToken cancellationToken = default);
    Task<ListDefinition> SaveAsync(ListDefinition definition, bool saveAsTemplate, string? templateName = null, CancellationToken cancellationToken = default, bool createNewTemplate = false);
    Task DeleteAsync(Guid listId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListTemplate>> GetTemplatesAsync(CancellationToken cancellationToken = default);
    Task<ListTemplate?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<ListTemplate> SaveTemplateAsync(ListTemplate template, CancellationToken cancellationToken = default);
    Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ListRecordSourceLink>> GetSourceLinksAsync(Guid listId, CancellationToken cancellationToken = default);
    Task<ListRecordSourceLink> SaveSourceLinkAsync(ListRecordSourceLink link, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ListRecordSourceLink>> SaveSourceLinksAsync(IReadOnlyCollection<ListRecordSourceLink> links, CancellationToken cancellationToken = default);
}

/// <summary>
/// A configured list instance. RecordTemplateId points to the existing dynamic-form
/// template used by each item; DisplayDefinitionJson and CriteriaJson are versioned
/// application-owned documents, not SQLite-specific structures.
/// </summary>
public sealed record ListDefinition(
    Guid Id,
    Guid WorkspaceId,
    string Name,
    string Description,
    string? DataSourceKey,
    string CriteriaJson,
    Guid RecordTemplateId,
    string DisplayDefinitionJson,
    Guid? SavedTemplateId,
    bool IsEnabled,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string FieldMappingsJson = "[]");

/// <summary>
/// Optional reusable configuration. Saving this is independent from saving a list
/// instance, so users can create one-off lists without polluting their template catalog.
/// </summary>
public sealed record ListTemplate(
    Guid Id,
    Guid WorkspaceId,
    string Name,
    string Description,
    string? DataSourceKey,
    string CriteriaJson,
    Guid RecordTemplateId,
    string DisplayDefinitionJson,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string FieldMappingsJson = "[]");

/// <summary>
/// Maps a dynamic record field to a stable key exposed by a data-source provider.
/// </summary>
public sealed record ListFieldSourceMapping(Guid FieldDefinitionId, string SourceFieldKey, bool Required);

/// <summary>
/// Idempotent association between a source occurrence and its enriched dynamic-form
/// record. A record is retained when it falls out of criteria or its source disappears.
/// </summary>
public sealed record ListRecordSourceLink(
    Guid Id,
    Guid WorkspaceId,
    Guid ListDefinitionId,
    string DataSourceKey,
    string SourceOccurrenceId,
    Guid EntityRecordId,
    bool IsInCriteria,
    bool SourceMissing,
    DateTime LastSynchronizedAt);

/// <summary>
/// Provider-neutral contract for future sources such as Agenda, imports, or other
/// application collections. Source keys and occurrence IDs must be stable.
/// </summary>
public interface IListDataSourceProvider
{
    string Key { get; }
    Task<IReadOnlyList<ListDataSourceOccurrence>> GetOccurrencesAsync(
        ListDataSourceQuery query,
        CancellationToken cancellationToken = default);
}

public sealed record ListDataSourceQuery(
    string CriteriaJson,
    Guid? ContextEntityId,
    string? ContextEntityType,
    bool IgnoreCriteria = false);

public sealed record ListDataSourceOccurrence(
    string SourceOccurrenceId,
    IReadOnlyDictionary<string, string?> Values);

/// <summary>
/// The display definition is deliberately separate from the record template.
/// Every visible column must reference a field in that template and is therefore
/// required to have a source mapping or a user-entered value.
/// </summary>
public sealed record ListDisplayDefinition(
    int Version,
    IReadOnlyList<ListDisplayColumn> Columns,
    string? SortFieldKey,
    bool SortDescending)
{
    /// <summary>
    /// Number of occurrences shown by default when the list is embedded in another
    /// screen. The user can expand the list to see the remaining occurrences.
    /// </summary>
    public int MaxVisibleOccurrences { get; init; } = 3;
}

public sealed record ListDisplayColumn(
    Guid FieldDefinitionId,
    string Label,
    int DisplayOrder,
    bool Required);
