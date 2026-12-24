namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Dropdowns may either keep their legacy inline string options or reference a generic
/// list. The selected value for a list-backed dropdown is the stable list record ID.
/// </summary>
public sealed record ListDropdownOptions(
    int Version,
    Guid ListDefinitionId,
    Guid LabelFieldDefinitionId,
    Guid ListTemplateId = default);
