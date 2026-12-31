using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Maps Application dynamic-form read models to legacy MAUI presentation models.
/// Kept at the compatibility boundary so Application remains UI-independent.
/// </summary>
internal static class DynamicFormTemplatePresentationMapper
{
    internal static TemplateDefinition ToPresentation(DynamicFormTemplate source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new TemplateDefinition
        {
            Template = new EntityTemplate
            {
                Id = source.Id,
                WorkspaceId = source.WorkspaceId,
                OwnerEntityId = source.OwnerEntityId,
                OwnerEntityType = source.OwnerEntityType,
                IsReusable = source.IsReusable,
                IsSystem = source.IsSystem,
                Name = source.Name,
                EntityType = source.EntityType,
                CreatedAt = source.CreatedAt,
                UpdatedAt = source.UpdatedAt
            },
            Pages = source.Pages?.ToList() ?? [],
            StandaloneFields = (source.StandaloneFields ?? []).Select(field => new FieldDefinition
            {
                Id = field.Id,
                BlockDefinitionId = Guid.Empty,
                SourceFieldDefinitionId = field.SourceFieldDefinitionId,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToList(),
            Blocks = source.Blocks.Select(block => new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.Id,
                    TemplateId = source.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Fields = block.Fields.Select(field => new FieldDefinition
                {
                    Id = field.Id,
                    BlockDefinitionId = block.Id,
                    SourceFieldDefinitionId = field.SourceFieldDefinitionId,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }).ToList()
            }).ToList()
        };
    }
}
