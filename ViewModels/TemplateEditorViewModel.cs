using System.Collections.ObjectModel;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed class TemplateEditorViewModel(
    IDynamicFormTemplateEditorService formService,
    IAutomaticBackupService automaticBackupService,
    IListRepository? listRepository = null) : ObservableObject
{
    private readonly IDynamicFormTemplateEditorService _formService = formService;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;
    private readonly IListRepository? _listRepository = listRepository;
    private bool _isContactTemplate;

    public ObservableCollection<TemplateBlockEditorItem> Blocks { get; } = [];

    public ObservableCollection<DynamicFormTemplatePage> Pages { get; } = [];

    public ObservableCollection<TemplateFieldEditorItem> StandaloneFields { get; } = [];

    public ObservableCollection<TemplatePageEditorItem> PageItems { get; } = [];

    public ObservableCollection<TemplatePreviewItem> PreviewItems { get; } = [];

    private bool _isPreviewMode;
    public bool IsPreviewMode
    {
        get => _isPreviewMode;
        private set
        {
            if (SetProperty(ref _isPreviewMode, value))
                OnPropertyChanged(nameof(PreviewButtonText));
                OnPropertyChanged(nameof(IsStructureEditorVisible));
        }
    }

    public string PreviewButtonText => IsPreviewMode ? "Revenir à la structure" : "Voir l’aperçu";
    public bool IsStructureEditorVisible => !IsPreviewMode;

    public void TogglePreviewMode() => IsPreviewMode = !IsPreviewMode;

    public Guid SelectedPageId { get; private set; }

    public Guid TemplateId { get; private set; }

    public string TemplateName { get; private set; } = string.Empty;

    public bool CanSaveAsTemplate => _isContactTemplate;

    public async Task<IReadOnlyList<TemplateDefinition>> GetPageTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var templates = await _formService.GetTemplatesAsync(cancellationToken);
        return templates
            .Where(template => string.Equals(template.Template.EntityType, "ClientPage", StringComparison.OrdinalIgnoreCase))
            .OrderBy(template => template.Template.Name)
            .ToArray();
    }

    public async Task AddPageFromTemplateAsync(Guid pageTemplateId, CancellationToken cancellationToken = default)
    {
        var source = await _formService.GetTemplateAsync(pageTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de page est introuvable.");
        var sourcePage = source.Pages.OrderBy(page => page.DisplayOrder).FirstOrDefault()
            ?? throw new InvalidOperationException("Ce modèle ne contient aucune page.");

        var current = await _formService.GetTemplateAsync(TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche en cours est introuvable.");
        var newPageId = Guid.NewGuid();
        var newPage = new DynamicFormTemplatePage(
            newPageId,
            sourcePage.Title,
            current.Pages.Count,
            Array.Empty<DynamicFormTemplatePageItem>());
        var initialPages = current.Pages.OrderBy(page => page.DisplayOrder).Append(newPage)
            .Select((page, index) => page with { DisplayOrder = index }).ToArray();
        await _formService.UpdatePageLayoutAsync(TemplateId, initialPages, cancellationToken);

        var insertedItems = new List<DynamicFormTemplatePageItem>();
        var insertedBlockIds = new HashSet<Guid>();
        foreach (var item in sourcePage.Items.OrderBy(item => item.DisplayOrder))
        {
            if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) && item.BlockId is Guid sourceBlockId)
            {
                var sourceBlock = source.Blocks.First(block => block.Block.Id == sourceBlockId);
                var targetBlock = await _formService.AddBlockAsync(TemplateId, sourceBlock.Block.Name, cancellationToken);
                insertedBlockIds.Add(targetBlock.Id);
                foreach (var sourceField in sourceBlock.Fields.OrderBy(field => field.DisplayOrder))
                {
                    var targetField = await _formService.AddFieldAsync(
                        targetBlock.Id, sourceField.Label, sourceField.FieldType, cancellationToken);
                    targetField.OptionsJson = sourceField.OptionsJson;
                    await _formService.UpdateFieldAsync(targetField, cancellationToken);
                }
                insertedItems.Add(new DynamicFormTemplatePageItem("Block", targetBlock.Id, null, insertedItems.Count));
            }
            else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) && item.FieldId is Guid sourceFieldId)
            {
                var sourceField = source.StandaloneFields.First(field => field.Id == sourceFieldId);
                var targetField = await _formService.AddStandaloneFieldAsync(
                    TemplateId, newPageId, sourceField.Label, sourceField.FieldType, cancellationToken);
                targetField.OptionsJson = sourceField.OptionsJson;
                await _formService.UpdateFieldAsync(targetField, cancellationToken);
                insertedItems.Add(new DynamicFormTemplatePageItem("Field", null, targetField.Id, insertedItems.Count));
            }
            else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                     !string.IsNullOrWhiteSpace(item.ObjectKey))
            {
                insertedItems.Add(new DynamicFormTemplatePageItem("List", null, null, insertedItems.Count, null, item.ObjectKey));
            }
        }

        var latest = await _formService.GetTemplateAsync(TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche en cours est introuvable.");
        var finalPages = latest.Pages.OrderBy(page => page.DisplayOrder).Select(page =>
        {
            var retained = page.Items
                .Where(item => !(string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                                 item.BlockId is Guid blockId && insertedBlockIds.Contains(blockId)))
                .ToArray();
            return page.Id == newPageId
                ? page with { Title = sourcePage.Title, Items = insertedItems.ToArray() }
                : page with { Items = retained.Select((item, index) => item with { DisplayOrder = index }).ToArray() };
        }).ToArray();
        await _formService.UpdatePageLayoutAsync(TemplateId, finalPages, cancellationToken);
        SelectedPageId = newPageId;
        await ReloadPageLayoutAsync(cancellationToken);
        OnPropertyChanged(nameof(SelectedPageId));
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task<TemplateDefinition> SaveSelectedPageAsTemplateAsync(string name, CancellationToken cancellationToken = default)
    {
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Aucune page n’est sélectionnée.");
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est obligatoire.", nameof(name));

        var sourcePage = Pages.First(page => page.Id == SelectedPageId);
        var created = await _formService.CreateTemplateAsync(name.Trim(), "ClientPage", cancellationToken);
        var targetPage = created.Pages.OrderBy(page => page.DisplayOrder).First();
        var savedItems = new List<DynamicFormTemplatePageItem>();

        foreach (var item in PageItems)
        {
            if (item.Block is { } sourceBlock)
            {
                var block = await _formService.AddBlockAsync(created.Template.Id, sourceBlock.Name, cancellationToken);
                foreach (var sourceField in sourceBlock.Fields.OrderBy(field => field.DisplayOrder))
                {
                    var field = await _formService.AddFieldAsync(block.Id, sourceField.Label, sourceField.FieldType, cancellationToken);
                    field.OptionsJson = sourceField.Model.OptionsJson;
                    await _formService.UpdateFieldAsync(field, cancellationToken);
                }
                savedItems.Add(new DynamicFormTemplatePageItem("Block", block.Id, null, savedItems.Count));
            }
            else if (item.Field is { } sourceStandalone)
            {
                var field = await _formService.AddStandaloneFieldAsync(
                    created.Template.Id, targetPage.Id, sourceStandalone.Label, sourceStandalone.FieldType, cancellationToken);
                field.OptionsJson = sourceStandalone.Model.OptionsJson;
                await _formService.UpdateFieldAsync(field, cancellationToken);
                savedItems.Add(new DynamicFormTemplatePageItem("Field", null, field.Id, savedItems.Count));
            }
            else if (item.IsList)
            {
                savedItems.Add(new DynamicFormTemplatePageItem("List", null, null, savedItems.Count, null, item.ListKey));
            }
        }

        var saved = await _formService.GetTemplateAsync(created.Template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de page créé est introuvable.");
        var pages = saved.Pages.Select(page => page with
        {
            Title = sourcePage.Title,
            Items = page.Id == targetPage.Id ? savedItems.ToArray() : page.Items
        }).ToArray();
        await _formService.UpdatePageLayoutAsync(created.Template.Id, pages, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return await _formService.GetTemplateAsync(created.Template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de page n’a pas pu être relu.");
    }

    public async Task<TemplateDefinition> SaveAsTemplateAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        var template = _isContactTemplate
            ? await _formService.SaveClientTemplateAsync(TemplateId, name, cancellationToken)
            : await _formService.CloneTemplateAsync(TemplateId, name, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return template;
    }

    public async Task LoadAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await _formService.GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
        var isAppointmentRecordTemplate =
            string.Equals(template.Template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(template.Template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase);
        if (template.Template.IsSystem && !isAppointmentRecordTemplate)
            throw new InvalidOperationException("Les modèles intégrés sont verrouillés et ne peuvent pas être modifiés.");
        TemplateId = template.Template.Id;
        TemplateName = template.Template.Name;
        _isContactTemplate = template.Template.OwnerEntityId is not null &&
                             string.Equals(template.Template.OwnerEntityType, "Client", StringComparison.OrdinalIgnoreCase);
        Blocks.Clear();
        Pages.Clear();
        foreach (var page in template.Pages.OrderBy(page => page.DisplayOrder)) Pages.Add(page);
        SelectedPageId = Pages.FirstOrDefault()?.Id ?? Guid.Empty;
        StandaloneFields.Clear();
        foreach (var field in template.StandaloneFields.OrderBy(field => field.DisplayOrder))
            StandaloneFields.Add(new TemplateFieldEditorItem(field));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        var isAppointmentRecordTemplate =
            string.Equals(template.Template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(template.Template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase);
        var requiredBlockId = isAppointmentRecordTemplate
            ? template.Blocks.OrderBy(block => block.DisplayOrder).FirstOrDefault()?.Id
            : null;
        foreach (var block in template.Blocks)
        {
            Blocks.Add(new TemplateBlockEditorItem(block, requiredBlockId == block.Id));
        }
        RefreshPageItems();
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(CanSaveAsTemplate));
    }

    public void SelectPage(Guid pageId)
    {
        if (Pages.All(page => page.Id != pageId) || SelectedPageId == pageId) return;
        SelectedPageId = pageId;
        OnPropertyChanged(nameof(SelectedPageId));
        RefreshPageItems();
    }

    private void RefreshPageItems()
    {
        PageItems.Clear();
        var page = Pages.FirstOrDefault(item => item.Id == SelectedPageId);
        if (page is null) return;

        foreach (var item in page.Items.OrderBy(item => item.DisplayOrder))
        {
            if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) && item.BlockId is Guid blockId)
            {
                var block = Blocks.FirstOrDefault(candidate => candidate.Id == blockId);
                if (block is not null) PageItems.Add(TemplatePageEditorItem.ForBlock(block));
            }
            else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) && item.FieldId is Guid fieldId)
            {
                var field = StandaloneFields.FirstOrDefault(candidate => candidate.Id == fieldId);
                if (field is not null) PageItems.Add(TemplatePageEditorItem.ForField(field));
            }
            else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                     !string.IsNullOrWhiteSpace(item.ObjectKey))
            {
                PageItems.Add(TemplatePageEditorItem.ForList(item.ObjectKey));
            }
        }

        RefreshPreviewItems();
    }

    private void RefreshPreviewItems()
    {
        PreviewItems.Clear();
        foreach (var item in PageItems)
        {
            if (item.Block is { } block)
            {
                var preview = TemplatePreviewItem.ForBlock(block.Name);
                foreach (var field in block.Fields.OrderBy(field => field.DisplayOrder))
                    preview.Fields.Add(TemplatePreviewField.From(field));
                PreviewItems.Add(preview);
            }
            else if (item.Field is { } field)
            {
                var preview = TemplatePreviewItem.ForStandaloneField(field);
                PreviewItems.Add(preview);
            }
            else if (item.IsList)
            {
                PreviewItems.Add(TemplatePreviewItem.ForList(item.Title));
            }
        }
    }

    private async Task ReloadPageLayoutAsync(CancellationToken cancellationToken = default)
    {
        var template = await _formService.GetTemplateAsync(TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe plus.");
        Pages.Clear();
        foreach (var page in template.Pages.OrderBy(page => page.DisplayOrder)) Pages.Add(page);
        if (Pages.All(page => page.Id != SelectedPageId))
            SelectedPageId = Pages.FirstOrDefault()?.Id ?? Guid.Empty;
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        RefreshPageItems();
    }

    public async Task MovePageAsync(Guid pageId, int targetIndex, CancellationToken cancellationToken = default)
    {
        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = pages.FindIndex(page => page.Id == pageId);
        if (sourceIndex < 0 || pages.Count < 2) return;
        var page = pages[sourceIndex];
        pages.RemoveAt(sourceIndex);
        pages.Insert(Math.Clamp(targetIndex, 0, pages.Count), page);
        pages = pages.Select((entry, index) => entry with { DisplayOrder = index }).ToList();
        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var entry in pages) Pages.Add(entry);
        SelectedPageId = pageId;
        OnPropertyChanged(nameof(SelectedPageId));
        RefreshPageItems();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
    public async Task MovePageItemAsync(TemplatePageEditorItem item, int targetIndex, CancellationToken cancellationToken = default)
    {
        var sourceIndex = PageItems.IndexOf(item);
        if (sourceIndex < 0 || PageItems.Count == 0) return;
        targetIndex = Math.Clamp(targetIndex, 0, PageItems.Count - 1);
        if (sourceIndex == targetIndex) return;

        var reordered = PageItems.ToList();
        reordered.RemoveAt(sourceIndex);
        reordered.Insert(targetIndex, item);
        var pages = Pages.Select(page => page.Id == SelectedPageId
            ? page with { Items = reordered.Select((entry, index) => entry.ToPageItem(index)).ToArray() }
            : page).ToArray();
        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var page in pages) Pages.Add(page);
        PageItems.Move(sourceIndex, targetIndex);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MovePageItemToPageAsync(TemplatePageEditorItem item, Guid targetPageId, int targetIndex, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var movingReference = item.ToPageItem(0);
        bool Matches(DynamicFormTemplatePageItem entry) =>
            string.Equals(entry.Type, movingReference.Type, StringComparison.OrdinalIgnoreCase) &&
            (item.IsBlock ? entry.BlockId == movingReference.BlockId :
             item.IsStandaloneField ? entry.FieldId == movingReference.FieldId :
             string.Equals(entry.ObjectKey, movingReference.ObjectKey, StringComparison.OrdinalIgnoreCase));
        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourcePageIndex = pages.FindIndex(page => page.Items.Any(Matches));
        var targetPageIndex = pages.FindIndex(page => page.Id == targetPageId);
        if (sourcePageIndex < 0 || targetPageIndex < 0) return;
        var sourcePage = pages[sourcePageIndex];
        var sourceItems = sourcePage.Items.OrderBy(entry => entry.DisplayOrder).ToList();
        var sourceItemIndex = sourceItems.FindIndex(Matches);
        if (sourceItemIndex < 0) return;
        var moving = sourceItems[sourceItemIndex];
        sourceItems.RemoveAt(sourceItemIndex);
        if (sourcePageIndex == targetPageIndex)
        {
            targetIndex = Math.Clamp(targetIndex, 0, sourceItems.Count);
            sourceItems.Insert(targetIndex, moving);
            pages[sourcePageIndex] = sourcePage with { Items = sourceItems.Select((entry, index) => entry with { DisplayOrder = index }).ToArray() };
        }
        else
        {
            var targetPage = pages[targetPageIndex];
            var targetItems = targetPage.Items.OrderBy(entry => entry.DisplayOrder).ToList();
            targetItems.Insert(Math.Clamp(targetIndex, 0, targetItems.Count), moving);
            pages[sourcePageIndex] = sourcePage with { Items = sourceItems.Select((entry, index) => entry with { DisplayOrder = index }).ToArray() };
            pages[targetPageIndex] = targetPage with { Items = targetItems.Select((entry, index) => entry with { DisplayOrder = index }).ToArray() };
        }
        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var page in pages) Pages.Add(page);
        SelectedPageId = targetPageId;
        OnPropertyChanged(nameof(SelectedPageId));
        RefreshPageItems();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
    private async Task PlaceBlockOnSelectedPageAsync(Guid blockId, CancellationToken cancellationToken)
    {
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Le modèle ne contient aucune page.");

        var pages = Pages.Select(page =>
        {
            var retainedItems = page.Items
                .Where(item => !(string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) && item.BlockId == blockId))
                .ToList();
            if (page.Id == SelectedPageId)
                retainedItems.Add(new DynamicFormTemplatePageItem("Block", blockId, null, retainedItems.Count));
            return page with
            {
                Items = retainedItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
            };
        }).ToArray();

        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var page in pages) Pages.Add(page);
        RefreshPageItems();
    }

    public async Task AddListObjectAsync(string objectKey, CancellationToken cancellationToken = default)
    {
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Le modèle ne contient aucune page.");
        if (!string.Equals(objectKey, "agenda", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(objectKey, "agenda-widget", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Ce type de liste n’est pas pris en charge.", nameof(objectKey));

        var existingPage = Pages.FirstOrDefault(page =>
            page.Items.Any(item => string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                                   string.Equals(item.ObjectKey, objectKey, StringComparison.OrdinalIgnoreCase)));
        if (existingPage is not null)
        {
            if (existingPage.Id != SelectedPageId)
                throw new InvalidOperationException("Cette liste est déjà présente sur une autre page.");
            RefreshPageItems();
            return;
        }

        var pages = Pages.Select(page =>
        {
            if (page.Id != SelectedPageId)
                return page;
            var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
            items.Add(new DynamicFormTemplatePageItem("List", null, null, items.Count, null, objectKey));
            return page with { Items = items.ToArray() };
        }).ToArray();

        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var page in pages) Pages.Add(page);
        RefreshPageItems();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteListObjectAsync(TemplatePageEditorItem item, CancellationToken cancellationToken = default)
    {
        if (!item.IsList)
            return;
        var pages = Pages.Select(page => page with
        {
            Items = page.Items
                .Where(entry => !(string.Equals(entry.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                                  string.Equals(entry.ObjectKey, item.ListKey, StringComparison.OrdinalIgnoreCase)))
                .Select((entry, index) => entry with { DisplayOrder = index }).ToArray()
        }).ToArray();
        await _formService.UpdatePageLayoutAsync(TemplateId, pages, cancellationToken);
        Pages.Clear();
        foreach (var page in pages) Pages.Add(page);
        RefreshPageItems();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task AddBlockAsync(string name, CancellationToken cancellationToken = default)
    {
        var block = await _formService.AddBlockAsync(TemplateId, name?.Trim() ?? string.Empty, cancellationToken);
        Blocks.Add(new TemplateBlockEditorItem(new BlockDefinitionModel { Block = block }));
        RefreshBlockOrders();
        await PlaceBlockOnSelectedPageAsync(block.Id, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        _formService.GetBlockTemplatesAsync(cancellationToken);

    public async Task AddBlockFromTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        var model = await _formService.AddBlockFromTemplateAsync(TemplateId, blockTemplateId, cancellationToken);
        Blocks.Add(new TemplateBlockEditorItem(model));
        RefreshBlockOrders();
        await PlaceBlockOnSelectedPageAsync(model.Block.Id, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task SaveBlockAsTemplateAsync(TemplateBlockEditorItem block, string name, CancellationToken cancellationToken = default)
    {
        await _formService.SaveBlockTemplateAsync(
            name,
            block.Name,
            block.Fields.Select(field => field.Model).ToList(),
            cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task AddStandaloneFieldAsync(string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Le modèle ne contient aucune page.");

        var field = await _formService.AddStandaloneFieldAsync(
            TemplateId, SelectedPageId, label.Trim(), fieldType, cancellationToken);
        if (fieldType == FieldType.Dropdown)
        {
            field.OptionsJson = JsonSerializer.Serialize(new[] { "Option 1", "Option 2" });
            await _formService.UpdateFieldAsync(field, cancellationToken);
        }
        StandaloneFields.Add(new TemplateFieldEditorItem(field));
        await ReloadPageLayoutAsync(cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task AddFieldAsync(TemplateBlockEditorItem block, string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        var field = await _formService.AddFieldAsync(block.Id, label?.Trim() ?? string.Empty, fieldType, cancellationToken);
        if (fieldType == FieldType.Dropdown)
        {
            field.OptionsJson = JsonSerializer.Serialize(new[] { "Option 1", "Option 2" });
            await _formService.UpdateFieldAsync(field, cancellationToken);
        }
        block.Fields.Add(new TemplateFieldEditorItem(field));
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
        await _formService.UpdateFieldAsync(field.Model, cancellationToken);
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
        FieldType.AgendaHistory => "Historique agenda",
        _ => "Nouveau champ"
    };

    public async Task<IReadOnlyList<ListTemplate>> GetAvailableListTemplatesAsync(CancellationToken cancellationToken = default)
    {
        if (_listRepository is null)
            return [];
        return (await _listRepository.GetTemplatesAsync(cancellationToken))
            .Where(template => string.Equals(template.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public async Task ConfigureDropdownFromListTemplateAsync(
        TemplateFieldEditorItem field,
        ListTemplate listTemplate,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(listTemplate);
        if (!field.IsDropdown)
            throw new InvalidOperationException("Seuls les champs de type liste déroulante peuvent utiliser un modèle de liste.");
        var display = JsonSerializer.Deserialize<ListDisplayDefinition>(listTemplate.DisplayDefinitionJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var columns = display?.Columns.OrderBy(column => column.DisplayOrder).ToArray() ?? [];
        var labelColumn = columns.FirstOrDefault(column =>
                string.Equals(column.Label, "Objet", StringComparison.OrdinalIgnoreCase))
            ?? columns.FirstOrDefault(column =>
                !string.Equals(column.Label, "Client", StringComparison.OrdinalIgnoreCase))
            ?? columns.FirstOrDefault()
            ?? throw new InvalidOperationException("Le modèle doit avoir au moins une colonne visible pour fournir les libellés.");
        var options = new ListDropdownOptions(1, Guid.Empty, labelColumn.FieldDefinitionId, listTemplate.Id);
        field.Model.OptionsJson = JsonSerializer.Serialize(options, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        field.RefreshConfiguration();
        await _formService.UpdateFieldAsync(field.Model, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task UseStaticDropdownOptionsAsync(
        TemplateFieldEditorItem field,
        string optionsText,
        CancellationToken cancellationToken = default)
    {
        if (!field.IsDropdown) return;
        var options = optionsText.Split([';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (options.Count < 2)
            throw new InvalidOperationException("Une liste déroulante doit contenir au moins deux options.");
        field.Model.OptionsJson = JsonSerializer.Serialize(options);
        field.OptionsText = string.Join("; ", options);
        field.RefreshConfiguration();
        await _formService.UpdateFieldAsync(field.Model, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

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
        field.RefreshConfiguration();
        await _formService.UpdateFieldAsync(field.Model, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task RenameBlockAsync(TemplateBlockEditorItem block, string name, CancellationToken cancellationToken = default)
    {
        block.Name = name.Trim();
        await _formService.UpdateBlockAsync(block.Model, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task RenameFieldAsync(TemplateFieldEditorItem field, string label, CancellationToken cancellationToken = default)
    {
        field.Label = label.Trim();
        await _formService.UpdateFieldAsync(field.Model, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteBlockAsync(TemplateBlockEditorItem block, CancellationToken cancellationToken = default)
    {
        await _formService.DeleteBlockAsync(block.Id, cancellationToken);
        Blocks.Remove(block);
        RefreshBlockOrders();
        await ReloadPageLayoutAsync(cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteStandaloneFieldAsync(TemplateFieldEditorItem field, CancellationToken cancellationToken = default)
    {
        await _formService.DeleteFieldAsync(field.Id, cancellationToken);
        StandaloneFields.Remove(field);
        await ReloadPageLayoutAsync(cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveStandaloneFieldAsync(TemplateFieldEditorItem field, int targetIndex, CancellationToken cancellationToken = default)
    {
        var pageItem = PageItems.FirstOrDefault(item => item.Field == field);
        if (pageItem is not null)
            await MovePageItemAsync(pageItem, targetIndex, cancellationToken);
    }

    public async Task DeleteFieldAsync(TemplateFieldEditorItem field, TemplateBlockEditorItem block, CancellationToken cancellationToken = default)
    {
        await _formService.DeleteFieldAsync(field.Id, cancellationToken);
        block.Fields.Remove(field);
        RefreshFieldOrders(block);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveBlockAsync(TemplateBlockEditorItem block, int offset, CancellationToken cancellationToken = default)
    {
        var pageItem = PageItems.FirstOrDefault(item => item.Block == block);
        if (pageItem is not null)
        {
            await MovePageItemAsync(pageItem, PageItems.IndexOf(pageItem) + offset, cancellationToken);
            return;
        }
        await _formService.MoveBlockAsync(TemplateId, block.Id, offset, cancellationToken);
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
        await _formService.MoveFieldAsync(block.Id, field.Id, offset, cancellationToken);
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
    public TemplateBlockEditorItem(BlockDefinitionModel model, bool isRequiredSection = false)
    {
        Model = model.Block;
        IsRequiredSection = isRequiredSection;
        Fields = new ObservableCollection<TemplateFieldEditorItem>(model.Fields.Select(field => new TemplateFieldEditorItem(field)));
        if (IsRequiredSection)
        {
            foreach (var field in Fields)
                field.IsSystemRequired = true;
        }
        Fields.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsLegacyAgendaHistoryOnly));
    }

    public BlockDefinition Model { get; }
    public ObservableCollection<TemplateFieldEditorItem> Fields { get; }
    public Guid Id => Model.Id;
    public bool IsLegacyAgendaHistoryOnly => Fields.Count > 0 && Fields.All(templateField => templateField.IsLegacyAgendaHistory);
    public bool IsRequiredSection { get; }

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
    private bool isListBacked;
    public TemplateFieldEditorItem(FieldDefinition model)
    {
        Model = model;
        RefreshConfiguration();
    }

    public void RefreshConfiguration()
    {
        try
        {
            using var document = JsonDocument.Parse(Model.OptionsJson);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                JsonSerializer.Deserialize<ListDropdownOptions>(Model.OptionsJson,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)) is { LabelFieldDefinitionId: var fieldId } configuration &&
                fieldId != Guid.Empty &&
                (configuration.ListDefinitionId != Guid.Empty || configuration.ListTemplateId != Guid.Empty))
            {
                isListBacked = true;
                optionsText = string.Empty;
            }
            else
            {
                isListBacked = false;
                optionsText = string.Join("; ", JsonSerializer.Deserialize<List<string>>(Model.OptionsJson) ?? []);
            }
        }
        catch (JsonException)
        {
            isListBacked = false;
            optionsText = string.Empty;
        }
        OnPropertyChanged(nameof(IsListBacked));
        OnPropertyChanged(nameof(OptionsText));
    }

    public bool IsListBacked => isListBacked;

    public FieldDefinition Model { get; }
    public Guid Id => Model.Id;
    public bool IsSystemRequired { get; set; }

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
                OnPropertyChanged(nameof(FieldTypeLabel));
                OnPropertyChanged(nameof(Icon));
                RefreshConfiguration();
            }
        }
    }

    public bool IsDropdown => FieldType == FieldType.Dropdown;
    public string Icon => FieldType switch
    {
        FieldType.Address or FieldType.GeoPoint => "map_pin.svg",
        FieldType.Phone => "phone_call.svg",
        FieldType.Email => "mail.svg",
        FieldType.Url => "link.svg",
        FieldType.Document => "file_text.svg",
        FieldType.Comment or FieldType.LongText => "message_circle.svg",
        FieldType.Meetings or FieldType.AgendaHistory => "calendar_days.svg",
        FieldType.Dropdown => "layers.svg",
        _ => "file_text.svg"
    };
    public bool IsLegacyAgendaHistory => FieldType is FieldType.Meetings or FieldType.AgendaHistory;

    public string FieldTypeLabel => FieldType switch
    {
        FieldType.ShortText => "Texte court",
        FieldType.LongText => "Texte long",
        FieldType.Number => "Nombre",
        FieldType.Date => "Date",
        FieldType.Phone => "Téléphone",
        FieldType.Address => "Adresse",
        FieldType.GeoPoint => "Coordonnées GPS",
        FieldType.Email => "Email",
        FieldType.Url => "Lien web",
        FieldType.Checkbox => "Case à cocher",
        FieldType.Dropdown => "Liste déroulante",
        FieldType.Comment => "Commentaire",
        FieldType.Document => "Document",
        FieldType.Meetings => "Rendez-vous",
        FieldType.AgendaHistory => "Historique agenda",
        _ => "Champ"
    };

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


public sealed class TemplatePageEditorItem
{
    private TemplatePageEditorItem(TemplateBlockEditorItem? block, TemplateFieldEditorItem? field, string? listKey)
    {
        Block = block;
        Field = field;
        ListKey = listKey;
    }

    public TemplateBlockEditorItem? Block { get; }
    public TemplateFieldEditorItem? Field { get; }
    public string? ListKey { get; }
    public bool IsBlock => Block is not null;
    public bool IsStandaloneField => Field is not null;
    public bool IsList => !string.IsNullOrWhiteSpace(ListKey);
    public string Title => Block?.Name ?? Field?.Label ?? (ListKey == "agenda-widget" ? "Agenda" : ListKey == "agenda" ? "Historique agenda" : "Liste");
    public string Description => ListKey switch
    {
        "agenda-widget" => "Consulter les rendez-vous et en ajouter directement depuis la fiche.",
        "agenda" => "Retrouver les rendez-vous et ouvrir leur compte rendu.",
        _ => "Liste d’éléments réutilisable."
    };
    public string Icon => ListKey == "agenda-widget" ? "calendar_days.svg" : "agenda" == ListKey ? "history.svg" : "layers.svg";

    public static TemplatePageEditorItem ForBlock(TemplateBlockEditorItem block) => new(block, null, null);
    public static TemplatePageEditorItem ForField(TemplateFieldEditorItem field) => new(null, field, null);
    public static TemplatePageEditorItem ForList(string listKey) => new(null, null, listKey);

    public DynamicFormTemplatePageItem ToPageItem(int displayOrder) => IsBlock
        ? new DynamicFormTemplatePageItem("Block", Block!.Id, null, displayOrder)
        : IsStandaloneField
            ? new DynamicFormTemplatePageItem("Field", null, Field!.Id, displayOrder)
            : new DynamicFormTemplatePageItem("List", null, null, displayOrder, null, ListKey);
}



public sealed class TemplatePreviewItem
{
    private TemplatePreviewItem(string title) => Title = title;
    public string Title { get; }
    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    public ObservableCollection<TemplatePreviewField> Fields { get; } = [];

    public static TemplatePreviewItem ForBlock(string title) => new(title);
    public static TemplatePreviewItem ForStandaloneField(TemplateFieldEditorItem field)
    {
        var item = new TemplatePreviewItem(string.Empty);
        item.Fields.Add(TemplatePreviewField.From(field));
        return item;
    }

    public static TemplatePreviewItem ForList(string title) => new($"Liste : {title}");
}

public sealed class TemplatePreviewField
{
    private TemplatePreviewField(string label, string exampleValue)
    {
        Label = label;
        ExampleValue = exampleValue;
    }

    public string Label { get; }
    public string ExampleValue { get; }

    public static TemplatePreviewField From(TemplateFieldEditorItem field)
    {
        var example = field.FieldType switch
        {
            FieldType.ShortText => "Texte à saisir",
            FieldType.LongText => "Votre réponse…",
            FieldType.Number => "0",
            FieldType.Date => "JJ/MM/AAAA",
            FieldType.Phone => "Numéro de téléphone",
            FieldType.Address => "Adresse",
            FieldType.GeoPoint => "Coordonnées GPS",
            FieldType.Email => "nom@exemple.com",
            FieldType.Url => "https://",
            FieldType.Checkbox => "☐ Oui   ☐ Non",
            FieldType.Dropdown => "Choisissez une option",
            FieldType.Comment => "Ajouter un commentaire…",
            FieldType.Document => "Aucun document ajouté",
            FieldType.Meetings => "Aucun rendez-vous",
            FieldType.AgendaHistory => "Historique des rendez-vous",
            _ => "Valeur du champ"
        };
        return new TemplatePreviewField(field.Label, example);
    }
}

public sealed class TemplatePageItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? BlockTemplate { get; set; }
    public DataTemplate? StandaloneFieldTemplate { get; set; }
    public DataTemplate? ListTemplate { get; set; }

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container) =>
        item is TemplatePageEditorItem { IsBlock: true }
            ? BlockTemplate ?? throw new InvalidOperationException("Le modèle d'affichage des blocs n'est pas configuré.")
            : item is TemplatePageEditorItem { IsList: true }
                ? ListTemplate ?? throw new InvalidOperationException("Le modèle d'affichage des listes n'est pas configuré.")
                : StandaloneFieldTemplate ?? throw new InvalidOperationException("Le modèle d'affichage des champs n'est pas configuré.");
}
