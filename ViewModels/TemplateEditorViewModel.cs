using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed class TemplateEditorViewModel(
    IDynamicFormService formService,
    IDynamicFormQueries formQueries,
    IDynamicFormCommands formCommands,
    IAutomaticBackupService automaticBackupService) : ObservableObject
{
    private readonly IDynamicFormService _formService = formService;
    private readonly IDynamicFormQueries _formQueries = formQueries;
    private readonly IDynamicFormCommands _formCommands = formCommands;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;
    private bool _isContactTemplate;

    public ObservableCollection<TemplateBlockEditorItem> Blocks { get; } = [];

    public Guid TemplateId { get; private set; }

    public string TemplateName { get; private set; } = string.Empty;

    public bool CanSaveAsTemplate => _isContactTemplate;

    public async Task<TemplateDefinition> SaveAsTemplateAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        var template = await _formCommands.CloneTemplateAsync(
            TemplateId,
            name,
            requireClientOwnedSource: _isContactTemplate,
            cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return new TemplateDefinition
        {
            Template = new EntityTemplate
            {
                Id = template.Id,
                WorkspaceId = template.WorkspaceId,
                OwnerClientId = template.OwnerClientId,
                IsReusable = template.IsReusable,
                IsSystem = template.IsSystem,
                Name = template.Name,
                EntityType = template.EntityType
            },
            Blocks = template.Blocks.Select(block => new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.Id,
                    TemplateId = template.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Fields = block.Fields.Select(field => new FieldDefinition
                {
                    Id = field.Id,
                    LogicalId = field.LogicalId,
                    BlockDefinitionId = block.Id,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }).ToList()
            }).ToList()
        };
    }

    public async Task LoadAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await _formQueries.GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
        if (template.IsSystem)
            throw new InvalidOperationException("Les modèles intégrés sont verrouillés et ne peuvent pas être modifiés.");

        // Temporary Presentation adapter: keep the existing editor controls stable
        // while removing their read dependency on the legacy SQLite service.
        TemplateId = template.Id;
        TemplateName = template.Name;
        _isContactTemplate = template.OwnerClientId is not null;
        Blocks.Clear();
        foreach (var block in template.Blocks.OrderBy(item => item.DisplayOrder))
        {
            var model = new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.Id,
                    TemplateId = template.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Fields = block.Fields.OrderBy(item => item.DisplayOrder).Select(field => new FieldDefinition
                {
                    Id = field.Id,
                    BlockDefinitionId = block.Id,
                    LogicalId = field.LogicalId,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }).ToList()
            };
            Blocks.Add(new TemplateBlockEditorItem(model));
        }
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(CanSaveAsTemplate));
    }

    public async Task AddBlockAsync(string name, CancellationToken cancellationToken = default)
    {
        var block = await _formCommands.AddBlockAsync(
            TemplateId,
            string.IsNullOrWhiteSpace(name) ? "Nouveau bloc" : name,
            cancellationToken);
        Blocks.Add(new TemplateBlockEditorItem(new BlockDefinitionModel
        {
            Block = new BlockDefinition
            {
                Id = block.Id,
                TemplateId = TemplateId,
                Name = block.Name,
                DisplayOrder = block.DisplayOrder
            }
        }));
        RefreshBlockOrders();
    }

    public async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default)
    {
        var templates = await _formQueries.GetBlockTemplatesAsync(cancellationToken);
        return templates.Select(template => new BlockTemplateDefinition
        {
            Template = new BlockTemplate
            {
                Id = template.Id,
                Name = template.Name,
                BlockName = template.BlockName
            },
            Fields = template.Fields.Select(field => new BlockTemplateField
            {
                Id = field.Id,
                BlockTemplateId = template.Id,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToArray()
        }).ToArray();
    }

    public async Task AddBlockFromTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        var block = await _formCommands.AddBlockFromTemplateAsync(TemplateId, blockTemplateId, cancellationToken);
        Blocks.Add(new TemplateBlockEditorItem(new BlockDefinitionModel
        {
            Block = new BlockDefinition
            {
                Id = block.Id,
                TemplateId = TemplateId,
                Name = block.Name,
                DisplayOrder = block.DisplayOrder
            },
            Fields = block.Fields.Select(field => new FieldDefinition
            {
                Id = field.Id,
                LogicalId = field.LogicalId,
                BlockDefinitionId = block.Id,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToList()
        }));
        RefreshBlockOrders();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task SaveBlockAsTemplateAsync(TemplateBlockEditorItem block, string name, CancellationToken cancellationToken = default)
    {
        await _formCommands.SaveBlockTemplateAsync(
            name,
            block.Name,
            block.Fields.Select(field => new DynamicBlockTemplateFieldInput(
                field.Label,
                field.FieldType,
                field.DisplayOrder,
                field.Model.OptionsJson)).ToArray(),
            cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task AddFieldAsync(TemplateBlockEditorItem block, string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        var optionsJson = fieldType == FieldType.Dropdown
            ? JsonSerializer.Serialize(new[] { "Option 1", "Option 2" })
            : "[]";
        var field = await _formCommands.AddFieldAsync(
            block.Id,
            string.IsNullOrWhiteSpace(label) ? GetDefaultLabel(fieldType) : label,
            fieldType,
            optionsJson,
            cancellationToken);
        block.Fields.Add(new TemplateFieldEditorItem(new FieldDefinition
        {
            Id = field.Id,
            LogicalId = field.LogicalId,
            BlockDefinitionId = block.Id,
            Label = field.Label,
            FieldType = field.FieldType,
            DisplayOrder = field.DisplayOrder,
            OptionsJson = field.OptionsJson
        }));
        RefreshFieldOrders(block);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task ChangeFieldTypeAsync(TemplateFieldEditorItem field, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        field.FieldType = fieldType;
        if (fieldType == FieldType.Dropdown && string.IsNullOrWhiteSpace(field.OptionsText))
        {
            field.Model.OptionsJson = JsonSerializer.Serialize(new[] { "Option 1", "Option 2" });
            field.OptionsText = "Option 1; Option 2";
        }
        await _formCommands.UpdateFieldAsync(field.Id, field.Label, field.FieldType, field.DisplayOrder, field.Model.OptionsJson, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    private static string GetDefaultLabel(FieldType fieldType) => fieldType switch
    {
        FieldType.ShortText => "Texte",
        FieldType.LongText => "Texte long",
        FieldType.Number => "Nombre",
        FieldType.Date => "Date",
        FieldType.Phone => "Téléphone",
        FieldType.Address => "Adresse",
        FieldType.GeoPoint => "Coordonnées GPS",
        FieldType.Email => "Email",
        FieldType.Url => "URL",
        FieldType.Checkbox => "Case à cocher",
        FieldType.Dropdown => "Liste déroulante",
        FieldType.Comment => "Commentaire",
        FieldType.Document => "Document",
        FieldType.Meetings => "Agenda / rendez-vous",
        _ => "Nouveau champ"
    };

    public async Task UpdateFieldOptionsAsync(TemplateFieldEditorItem field, string optionsText, CancellationToken cancellationToken = default)
    {
        if (field.FieldType != FieldType.Dropdown) return;
        var options = optionsText.Split([';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (options.Count < 2)
            throw new InvalidOperationException("Une liste déroulante doit contenir au moins deux options, séparées par des points-virgules ou des retours à la ligne.");

        field.Model.OptionsJson = JsonSerializer.Serialize(options);
        field.OptionsText = string.Join("; ", options);
        await _formCommands.UpdateFieldAsync(field.Id, field.Label, field.FieldType, field.DisplayOrder, field.Model.OptionsJson, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }


    public async Task RenameBlockAsync(TemplateBlockEditorItem block, string name, CancellationToken cancellationToken = default)
    {
        block.Name = name.Trim();
        await _formCommands.UpdateBlockAsync(block.Id, block.Name, block.DisplayOrder, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task RenameFieldAsync(TemplateFieldEditorItem field, string label, CancellationToken cancellationToken = default)
    {
        field.Label = label.Trim();
        await _formCommands.UpdateFieldAsync(field.Id, field.Label, field.FieldType, field.DisplayOrder, field.Model.OptionsJson, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteBlockAsync(TemplateBlockEditorItem block, CancellationToken cancellationToken = default)
    {
        await _formCommands.DeleteBlockAsync(block.Id, cancellationToken);
        Blocks.Remove(block);
        RefreshBlockOrders();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteFieldAsync(TemplateFieldEditorItem field, TemplateBlockEditorItem block, CancellationToken cancellationToken = default)
    {
        await _formCommands.DeleteFieldAsync(field.Id, cancellationToken);
        block.Fields.Remove(field);
        RefreshFieldOrders(block);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveBlockAsync(TemplateBlockEditorItem block, int offset, CancellationToken cancellationToken = default)
    {
        await _formCommands.MoveBlockAsync(TemplateId, block.Id, offset, cancellationToken);
        var index = Blocks.IndexOf(block);
        var target = Math.Clamp(index + offset, 0, Blocks.Count - 1);
        if (index != target)
        {
            Blocks.Move(index, target);
        }
        RefreshBlockOrders();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveFieldAsync(TemplateFieldEditorItem field, TemplateBlockEditorItem block, int offset, CancellationToken cancellationToken = default)
    {
        await _formCommands.MoveFieldAsync(block.Id, field.Id, offset, cancellationToken);
        var index = block.Fields.IndexOf(field);
        var target = Math.Clamp(index + offset, 0, block.Fields.Count - 1);
        if (index != target)
        {
            block.Fields.Move(index, target);
        }
        RefreshFieldOrders(block);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    private void RefreshBlockOrders()
    {
        for (var index = 0; index < Blocks.Count; index++)
        {
            Blocks[index].DisplayOrder = index;
        }
    }

    private static void RefreshFieldOrders(TemplateBlockEditorItem block)
    {
        for (var index = 0; index < block.Fields.Count; index++)
        {
            block.Fields[index].DisplayOrder = index;
        }
    }
}

public sealed class TemplateBlockEditorItem : ObservableObject
{
    public TemplateBlockEditorItem(BlockDefinitionModel model)
    {
        Model = model.Block;
        Fields = new ObservableCollection<TemplateFieldEditorItem>(model.Fields.Select(field => new TemplateFieldEditorItem(field)));
    }

    public BlockDefinition Model { get; }
    public ObservableCollection<TemplateFieldEditorItem> Fields { get; }
    public Guid Id => Model.Id;

    public string Name
    {
        get => Model.Name;
        set => SetProperty(Model.Name, value, Model, (item, name) => item.Name = name);
    }

    public int DisplayOrder
    {
        get => Model.DisplayOrder;
        set => SetProperty(Model.DisplayOrder, value, Model, (item, order) => item.DisplayOrder = order);
    }
}

public sealed class TemplateFieldEditorItem : ObservableObject
{
    private string optionsText = string.Empty;
    public TemplateFieldEditorItem(FieldDefinition model)
    {
        Model = model;
        try
        {
            optionsText = string.Join("; ", JsonSerializer.Deserialize<List<string>>(model.OptionsJson) ?? []);
        }
        catch (JsonException)
        {
            optionsText = string.Empty;
        }
    }

    public FieldDefinition Model { get; }
    public Guid Id => Model.Id;

    public string Label
    {
        get => Model.Label;
        set => SetProperty(Model.Label, value, Model, (item, label) => item.Label = label);
    }

    public FieldType FieldType
    {
        get => Model.FieldType;
        set
        {
            if (SetProperty(Model.FieldType, value, Model, (item, type) => item.FieldType = type))
            {
                OnPropertyChanged(nameof(IsDropdown));
            }
        }
    }

    public bool IsDropdown => FieldType == FieldType.Dropdown;

    public string OptionsText
    {
        get => optionsText;
        set => SetProperty(ref optionsText, value);
    }


    public int DisplayOrder
    {
        get => Model.DisplayOrder;
        set => SetProperty(Model.DisplayOrder, value, Model, (item, order) => item.DisplayOrder = order);
    }
}
