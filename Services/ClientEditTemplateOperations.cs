using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Creates a useful first contact sheet with the main product capabilities already
/// placed on pages. Agenda widgets are page-level list objects, not non-editable fields.
/// </summary>
internal static class ClientEditTemplateOperations
{
    internal static TemplateDefinition CreateStarterTemplate(Func<Guid>? createId = null)
    {
        createId ??= Guid.NewGuid;

        var contactBlockId = createId();
        var followUpBlockId = createId();
        var addressId = createId();
        var phoneId = createId();
        var emailId = createId();
        var websiteId = createId();
        var commentId = createId();
        var documentId = createId();
        var firstPageId = createId();
        var historyPageId = createId();

        var contactFields = new List<FieldDefinition>
        {
            CreateField(addressId, contactBlockId, "Adresse", FieldType.Address, 0),
            CreateField(phoneId, contactBlockId, "Téléphone", FieldType.Phone, 1),
            CreateField(emailId, contactBlockId, "Email", FieldType.Email, 2),
            CreateField(websiteId, contactBlockId, "Site web", FieldType.Url, 3)
        };
        var followUpFields = new List<FieldDefinition>
        {
            CreateField(commentId, followUpBlockId, "Commentaires", FieldType.Comment, 0),
            CreateField(documentId, followUpBlockId, "Documents", FieldType.Document, 1)
        };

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
                    Block = new BlockDefinition { Id = contactBlockId, Name = "Coordonnées & localisation", DisplayOrder = 0 },
                    Fields = contactFields
                },
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition { Id = followUpBlockId, Name = "Notes & documents", DisplayOrder = 1 },
                    Fields = followUpFields
                }
            ],
            Pages =
            [
                new DynamicFormTemplatePage(
                    firstPageId,
                    "Fiche & agenda",
                    0,
                    [
                        new DynamicFormTemplatePageItem("Block", contactBlockId, null, 0),
                        new DynamicFormTemplatePageItem("List", null, null, 1, null, "agenda-widget"),
                        new DynamicFormTemplatePageItem("Block", followUpBlockId, null, 2)
                    ]),
                new DynamicFormTemplatePage(
                    historyPageId,
                    "Historique agenda",
                    1,
                    [
                        new DynamicFormTemplatePageItem("List", null, null, 0, null, "agenda")
                    ])
            ]
        };
    }

    private static FieldDefinition CreateField(
        Guid id,
        Guid blockId,
        string label,
        FieldType type,
        int displayOrder) => new()
    {
        Id = id,
        BlockDefinitionId = blockId,
        Label = label,
        FieldType = type,
        DisplayOrder = displayOrder
    };
}
