using UltimateManager.Domain.Entities;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

public sealed record ContactDraftField(
    Guid SourceId,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson,
    Guid? SourceIdentityId = null);

public sealed record ContactDraftBlock(
    Guid SourceId,
    string Name,
    int DisplayOrder,
    IReadOnlyList<ContactDraftField> Fields);

public sealed record ContactDraftDefinition(
    string EntityType,
    IReadOnlyList<ContactDraftBlock> Blocks,
    IReadOnlyList<ContactDraftField>? StandaloneFields = null,
    IReadOnlyList<DynamicFormTemplatePage>? Pages = null);

/// <summary>
/// Atomically creates a Contact and its private dynamic-form template, record and initial values.
/// </summary>
public interface IContactDraftRepository
{
    Task<Guid> CreateAsync(
        Contact contact,
        ContactDraftDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);
}
