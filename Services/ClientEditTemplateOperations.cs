using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Creates the initial dynamic-form structure for a new contact.
/// Kept separate from the editor ViewModel so its contract can be tested without UI state.
/// </summary>
internal static class ClientEditTemplateOperations
{
    internal static TemplateDefinition CreateStarterTemplate(Func<Guid>? createId = null)
    {
        createId ??= Guid.NewGuid;
        var addressBlockId = createId();
        var addressFieldId = createId();

        return new TemplateDefinition
        {
            Template = new EntityTemplate
            {
                Id = Guid.Empty,
                Name = "Fiche de départ",
                EntityType = "Client"
            },
            Blocks =
            [
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition { Id = addressBlockId, Name = "Adresse", DisplayOrder = 0 },
                    Fields =
                    [
                        new FieldDefinition
                        {
                            Id = addressFieldId,
                            BlockDefinitionId = addressBlockId,
                            Label = "Adresse",
                            FieldType = FieldType.Address,
                            DisplayOrder = 0
                        }
                    ]
                }
            ]
        };
    }
}
