using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

public sealed record ReusableContactTemplateField(
    Guid SourceId,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson,
    Guid? SourceIdentityId = null);

public sealed record ReusableContactTemplateBlock(
    Guid SourceId,
    string Name,
    int DisplayOrder,
    IReadOnlyList<ReusableContactTemplateField> Fields);

public sealed record ReusableContactTemplateDefinition(
    string EntityType,
    IReadOnlyList<ReusableContactTemplateBlock> Blocks,
    IReadOnlyList<ReusableContactTemplateField>? StandaloneFields = null,
    IReadOnlyList<DynamicFormTemplatePage>? Pages = null,
    Guid? SourceTemplateId = null);

/// <summary>Persists a reusable copy of a private Contact template.</summary>
public interface IContactTemplateRepository
{
    Task<Guid> SaveReusableAsync(
        Guid workspaceId,
        string name,
        ReusableContactTemplateDefinition definition,
        CancellationToken cancellationToken = default);
}

/// <summary>Read-only summary of a reusable-template propagation before any mutation.</summary>
public sealed record ContactTemplatePropagationPreview(
    int RequestedContactCount,
    int TargetContactCount,
    int MissingContactCount,
    int TargetPageCount,
    int TargetBlockCount,
    int TargetFieldCount,
    int TargetListCount,
    int ContactsWithExistingValues,
    int ValuesToPreserve,
    int ContactsBlocked,
    IReadOnlyList<string> BlockingReasons)
{
    public bool CanApply => MissingContactCount == 0 && ContactsBlocked == 0;
}

/// <summary>Previews and applies a reusable Contact template to existing Contact records.</summary>
public interface IContactTemplateDistributionRepository
{
    Task<ContactTemplatePropagationPreview> PreviewReusableAsync(
        Guid workspaceId,
        Guid templateId,
        ReusableContactTemplateDefinition definition,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default);

    Task<int> ApplyReusableAsync(
        Guid workspaceId,
        Guid templateId,
        ReusableContactTemplateDefinition definition,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default);
}


public sealed record ContactTemplateProvisioningResult(Guid RecordId, Guid TemplateId, bool WasCreated);

/// <summary>Ensures a Contact has a private dynamic template and record.</summary>
public interface IContactTemplateProvisioningRepository
{
    Task<ContactTemplateProvisioningResult> EnsurePrivateAsync(
        Guid workspaceId,
        Guid contactId,
        Guid sourceTemplateId,
        ReusableContactTemplateDefinition? source,
        CancellationToken cancellationToken = default);
}
