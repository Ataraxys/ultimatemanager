using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

public sealed record ReusableContactTemplateField(
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

public sealed record ReusableContactTemplateBlock(
    string Name,
    int DisplayOrder,
    IReadOnlyList<ReusableContactTemplateField> Fields);

public sealed record ReusableContactTemplateDefinition(
    string EntityType,
    IReadOnlyList<ReusableContactTemplateBlock> Blocks);

/// <summary>Persists a reusable copy of a private Contact template.</summary>
public interface IContactTemplateRepository
{
    Task<Guid> SaveReusableAsync(
        Guid workspaceId,
        string name,
        ReusableContactTemplateDefinition definition,
        CancellationToken cancellationToken = default);
}