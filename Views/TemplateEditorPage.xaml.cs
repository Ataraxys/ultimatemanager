using UltimateManager.Models.DynamicForms;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class TemplateEditorPage : ContentPage, IQueryAttributable
{
    private readonly TemplateEditorViewModel _viewModel;
    private TemplatePageEditorItem? _insertAnchor;
    private bool _insertAsStandalone;

    private static readonly IReadOnlyDictionary<string, FieldType> FieldTypes = new Dictionary<string, FieldType>
    {
        ["Texte court"] = FieldType.ShortText,
        ["Texte long"] = FieldType.LongText,
        ["Nombre"] = FieldType.Number,
        ["Date"] = FieldType.Date,
        ["Téléphone"] = FieldType.Phone,
        ["Adresse"] = FieldType.Address,
        ["Coordonnées GPS"] = FieldType.GeoPoint,
        ["Email"] = FieldType.Email,
        ["URL"] = FieldType.Url,
        ["Case à cocher"] = FieldType.Checkbox,
        ["Commentaire"] = FieldType.Comment,
        ["Document"] = FieldType.Document,
        ["Agenda / rendez-vous"] = FieldType.Meetings
    };

    public TemplateEditorPage(TemplateEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    public async void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && Guid.TryParse(value?.ToString(), out var id))
            await _viewModel.LoadAsync(id);
    }

    private void OnTogglePreviewClicked(object? sender, EventArgs e) =>
        _viewModel.TogglePreviewMode();

    private async Task<FieldType?> ChooseFieldTypeAsync(string title = "Type du champ")
    {
        var selected = await DisplayActionSheetAsync(title, "Annuler", null, FieldTypes.Keys.ToArray());
        return selected is not null && FieldTypes.TryGetValue(selected, out var type) ? type : null;
    }

    private async Task AddFieldToBlockAsync(TemplateBlockEditorItem block)
    {
        var type = await ChooseFieldTypeAsync("Quel type de champ ajouter ?");
        if (type is null) return;

        var label = await DisplayPromptAsync("Nom du champ", "Ce nom sera affiché sur la fiche.", "Ajouter", "Annuler");
        if (string.IsNullOrWhiteSpace(label)) return;

        await _viewModel.AddFieldAsync(block, label.Trim(), type.Value);
    }

    private async void OnAddFieldClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateBlockEditorItem block })
            await AddFieldToBlockAsync(block);
    }

    private async void OnAddStandaloneFieldClicked(object? sender, EventArgs e)
    {
        var type = await ChooseFieldTypeAsync("Quel type de champ ajouter ?");
        if (type is null) return;

        var label = await DisplayPromptAsync("Nom du champ", "Ce nom sera affiché sur la fiche.", "Ajouter", "Annuler");
        if (string.IsNullOrWhiteSpace(label)) return;

        try
        {
            await _viewModel.AddStandaloneFieldAsync(label.Trim(), type.Value);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnChangeFieldTypeClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateFieldEditorItem field } &&
            await ChooseFieldTypeAsync("Nouveau type du champ") is { } fieldType)
            await _viewModel.ChangeFieldTypeAsync(field, fieldType);
    }

    private async void OnEditFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field }) return;

        var actions = field.IsDropdown
            ? new[] { "Renommer", "Changer le type", "Modifier les options", "Utiliser un modèle de liste", "Supprimer" }
            : new[] { "Renommer", "Changer le type", "Supprimer" };
        var action = await DisplayActionSheetAsync($"Modifier « {field.Label} »", "Annuler", null, actions);
        switch (action)
        {
            case "Renommer":
                var label = await DisplayPromptAsync("Nom du champ", "Nom affiché sur la fiche", "Enregistrer", "Annuler", initialValue: field.Label);
                if (!string.IsNullOrWhiteSpace(label))
                    await _viewModel.RenameFieldAsync(field, label);
                break;
            case "Changer le type":
                if (await ChooseFieldTypeAsync("Nouveau type du champ") is { } fieldType)
                    await _viewModel.ChangeFieldTypeAsync(field, fieldType);
                break;
            case "Modifier les options":
                var options = await DisplayPromptAsync("Options de la liste", "Séparez les options par des points-virgules.", "Enregistrer", "Annuler", initialValue: field.OptionsText);
                if (!string.IsNullOrWhiteSpace(options))
                {
                    try { await _viewModel.UpdateFieldOptionsAsync(field, options); }
                    catch (Exception exception) { await DisplayAlertAsync("Options invalides", exception.Message, "OK"); }
                }
                break;
            case "Utiliser un modèle de liste":
                await ChooseListForDropdownAsync(field);
                break;
            case "Supprimer":
                var block = FindParentBlock(field);
                if (block is not null &&
                    await DisplayAlertAsync("Supprimer le champ", $"Supprimer « {field.Label} » ?", "Supprimer", "Annuler"))
                    await _viewModel.DeleteFieldAsync(field, block);
                break;
        }
    }

    private async void OnMoveFieldInBlockClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field }) return;
        var block = FindParentBlock(field);
        if (block is null) return;
        var otherFields = block.Fields.Where(item => item.Id != field.Id).ToList();
        var choices = otherFields.Select((item, index) => $"Avant : {item.Label} ({index + 1})").Append("À la fin du bloc").ToArray();
        var selected = await DisplayActionSheetAsync($"Déplacer « {field.Label} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(selected) || selected == "Annuler") return;
        var selectedIndex = Array.IndexOf(choices, selected);
        if (selectedIndex < 0) return;
        var currentIndex = block.Fields.IndexOf(field);
        var targetIndex = selected == "À la fin du bloc" ? block.Fields.Count - 1 : selectedIndex;
        var offset = targetIndex - currentIndex;
        if (offset == 0) return;
        try { await _viewModel.MoveFieldAsync(field, block, offset); }
        catch (Exception exception) { await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK"); }
    }
    private async void OnEditStandaloneFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field }) return;
        var actions = field.IsDropdown
            ? new[] { "Renommer", "Changer le type", "Modifier les options", "Utiliser un modèle de liste" }
            : new[] { "Renommer", "Changer le type" };
        var action = await DisplayActionSheetAsync($"Modifier « {field.Label} »", "Annuler", null, actions);
        if (action == "Renommer")
        {
            var label = await DisplayPromptAsync("Nom du champ", "Nom affiché sur la fiche", "Enregistrer", "Annuler", initialValue: field.Label);
            if (!string.IsNullOrWhiteSpace(label)) await _viewModel.RenameFieldAsync(field, label);
        }
        else if (action == "Changer le type" && await ChooseFieldTypeAsync("Nouveau type du champ") is { } type)
        {
            await _viewModel.ChangeFieldTypeAsync(field, type);
        }
        else if (action == "Modifier les options")
        {
            var options = await DisplayPromptAsync("Options de la liste", "Séparez les options par des points-virgules.", "Enregistrer", "Annuler", initialValue: field.OptionsText);
            if (!string.IsNullOrWhiteSpace(options))
            {
                try { await _viewModel.UseStaticDropdownOptionsAsync(field, options); }
                catch (Exception exception) { await DisplayAlertAsync("Options invalides", exception.Message, "OK"); }
            }
        }
        else if (action == "Utiliser un modèle de liste")
        {
            await ChooseListForDropdownAsync(field);
        }
    }

    private async Task ChooseListForDropdownAsync(TemplateFieldEditorItem field)
    {
        try
        {
            var lists = (await _viewModel.GetAvailableListTemplatesAsync())
                .OrderBy(list => list.Name)
                .ToArray();
            if (lists.Length == 0)
            {
                await DisplayAlertAsync("Aucun modèle disponible", "Enregistrez d’abord la configuration d’un historique comme modèle réutilisable.", "OK");
                return;
            }

            var labels = lists.Select(list => list.Name).ToArray();
            var selected = await DisplayActionSheetAsync("Choisir un modèle", "Annuler", null, labels);
            var index = Array.IndexOf(labels, selected);
            if (index < 0) return;
            await _viewModel.ConfigureDropdownFromListTemplateAsync(field, lists[index]);
            await DisplayAlertAsync("Modèle associé", $"Le champ utilisera les éléments du modèle « {lists[index].Name} », adaptés au contact courant.", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Association impossible", exception.Message, "OK");
        }
    }

    private async void OnDeleteStandaloneFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field }) return;
        if (await DisplayAlertAsync("Supprimer le champ", $"Supprimer « {field.Label} » ?", "Supprimer", "Annuler"))
            await _viewModel.DeleteStandaloneFieldAsync(field);
    }

    private async void OnSavePageAsTemplateClicked(object? sender, EventArgs e)
    {
        var currentPage = _viewModel.Pages.FirstOrDefault(page => page.Id == _viewModel.SelectedPageId);
        if (currentPage is null) return;
        var name = await DisplayPromptAsync("Enregistrer la page", "Nom du modèle de page", "Enregistrer", "Annuler", initialValue: currentPage.Title);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _viewModel.SaveSelectedPageAsTemplateAsync(name.Trim());
            await DisplayAlertAsync("Page enregistrée", "Le modèle de page est disponible dans vos modèles.", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnSaveAsTemplateClicked(object? sender, EventArgs e)
    {
        var defaultName = string.IsNullOrWhiteSpace(_viewModel.TemplateName)
            ? "Nouveau modèle"
            : $"Copie de {_viewModel.TemplateName}";
        var name = await DisplayPromptAsync("Enregistrer comme modèle", "Nom du modèle", "Enregistrer", "Annuler", defaultName);
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            await _viewModel.SaveAsTemplateAsync(name.Trim());
            await DisplayAlertAsync("Modèle sauvegardé", "Le modèle est maintenant disponible pour les autres contacts.", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK");
        }
    }

    private void OnInsertAfterItemClicked(object? sender, EventArgs e)
    {
        _insertAnchor = (sender as Button)?.BindingContext as TemplatePageEditorItem;
        _insertAsStandalone = false;
        AddElementSheet.IsVisible = true;
    }

    private void OnInsertAtPageEndClicked(object? sender, EventArgs e)
    {
        _insertAnchor = null;
        _insertAsStandalone = false;
        AddElementSheet.IsVisible = true;
    }

    private void OnCloseAddSheetClicked(object? sender, EventArgs e)
    {
        AddElementSheet.IsVisible = false;
        _insertAnchor = null;
        _insertAsStandalone = false;
    }

    private void OnAddStandaloneFromSheetClicked(object? sender, EventArgs e)
    {
        _insertAsStandalone = true;
        if (sender is Button button) button.Text = "✓ Champ indépendant sélectionné";
    }

    private async void OnAddPageFromTemplateClicked(object? sender, EventArgs e)
    {
        try
        {
            var templates = await _viewModel.GetPageTemplatesAsync();
            if (templates.Count == 0)
            {
                await DisplayAlertAsync("Aucun modèle", "Enregistrez d’abord une page comme modèle pour pouvoir la réutiliser.", "OK");
                return;
            }

            var choices = templates.Select(template => template.Template.Name).ToArray();
            var selected = await DisplayActionSheetAsync("Choisir un modèle de page", "Annuler", null, choices);
            var index = Array.IndexOf(choices, selected);
            if (index < 0) return;

            await _viewModel.AddPageFromTemplateAsync(templates[index].Template.Id);
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnAddFieldFromSheetClicked(object? sender, EventArgs e)
    {
        var type = await ChooseFieldTypeAsync("Quel type de champ ajouter ?");
        if (type is null) return;
        var defaultLabel = FieldTypes.FirstOrDefault(pair => pair.Value == type.Value).Key ?? "Nouveau champ";
        var label = await DisplayPromptAsync("Nom du champ", "Ce nom sera affiché sur la fiche.", "Ajouter", "Annuler", initialValue: defaultLabel);
        if (string.IsNullOrWhiteSpace(label)) return;
        await AddSelectedFieldAsync(label.Trim(), type.Value);
    }

    private async Task AddSelectedFieldAsync(string label, FieldType type)
    {
        try
        {
            if (_insertAnchor?.Block is { } block)
            {
                await _viewModel.AddFieldAsync(block, label, type);
            }
            else
            {
                var anchorIndex = _insertAnchor is null ? -1 : _viewModel.PageItems.IndexOf(_insertAnchor);
                await _viewModel.AddStandaloneFieldAsync(label, type);
                var addedField = _viewModel.StandaloneFields.LastOrDefault();
                var addedItem = addedField is null ? null : _viewModel.PageItems.FirstOrDefault(item => item.Field?.Id == addedField.Id);
                if (addedItem is not null && anchorIndex >= 0)
                    await _viewModel.MovePageItemAsync(addedItem, Math.Min(anchorIndex + 1, _viewModel.PageItems.Count - 1));
            }
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }

    private async void OnAddListFromSheetClicked(object? sender, EventArgs e)
    {
        var selected = await DisplayActionSheetAsync("Ajouter une liste", "Annuler", null, "Agenda", "Liste déroulante");
        if (selected == "Liste déroulante")
        {
            var label = await DisplayPromptAsync("Nom du champ", "Nom affiché sur la fiche.", "Ajouter", "Annuler", initialValue: "Liste déroulante");
            if (!string.IsNullOrWhiteSpace(label))
                await AddSelectedFieldAsync(label.Trim(), FieldType.Dropdown);
            return;
        }
        if (!string.Equals(selected, "Agenda", StringComparison.Ordinal))
            return;

        try
        {
            var anchorIndex = _insertAnchor is null ? -1 : _viewModel.PageItems.IndexOf(_insertAnchor);
            await _viewModel.AddListObjectAsync("agenda");
            var listItem = _viewModel.PageItems.FirstOrDefault(item => item.IsList && item.ListKey == "agenda");
            if (listItem is not null && anchorIndex >= 0)
                await _viewModel.MovePageItemAsync(listItem, Math.Min(anchorIndex + 1, _viewModel.PageItems.Count - 1));
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }

    private async void OnDeleteListItemClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplatePageEditorItem item } || !item.IsList)
            return;
        if (!await DisplayAlertAsync("Retirer la liste", "Retirer cette liste de la page ?", "Retirer", "Annuler"))
            return;
        try { await _viewModel.DeleteListObjectAsync(item); }
        catch (Exception exception) { await DisplayAlertAsync("Suppression impossible", exception.Message, "OK"); }
    }

    private async void OnAddFieldTypeClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string rawType } || !Enum.TryParse<FieldType>(rawType, out var type)) return;
        var defaultLabel = FieldTypes.FirstOrDefault(pair => pair.Value == type).Key ?? "Nouveau champ";
        var label = await DisplayPromptAsync("Nom du champ", "Ce nom sera affiché sur la fiche.", "Ajouter", "Annuler", initialValue: defaultLabel);
        if (string.IsNullOrWhiteSpace(label)) return;
        try
        {
            if (!_insertAsStandalone && _insertAnchor?.Block is { } block)
            {
                await _viewModel.AddFieldAsync(block, label.Trim(), type);
            }
            else
            {
                var anchorBlockId = _insertAnchor?.Block?.Id;
                var anchorFieldId = _insertAnchor?.Field?.Id;
                var anchorIndex = _insertAnchor is null ? -1 : _viewModel.PageItems.ToList().FindIndex(item => item.Block?.Id == anchorBlockId && anchorBlockId.HasValue || item.Field?.Id == anchorFieldId && anchorFieldId.HasValue);
                await _viewModel.AddStandaloneFieldAsync(label.Trim(), type);
                var addedField = _viewModel.StandaloneFields.LastOrDefault();
                var addedItem = addedField is null ? null : _viewModel.PageItems.FirstOrDefault(item => item.Field?.Id == addedField.Id);
                if (addedItem is not null && anchorIndex >= 0)
                    await _viewModel.MovePageItemAsync(addedItem, Math.Min(anchorIndex + 1, _viewModel.PageItems.Count - 1));
            }
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }

    private async void OnAddBlockFromSheetClicked(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Créer", "Annuler", initialValue: "Nouveau bloc");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var anchorBlockId = _insertAnchor?.Block?.Id;
            var anchorFieldId = _insertAnchor?.Field?.Id;
            var anchorIndex = _insertAnchor is null ? -1 : _viewModel.PageItems.ToList().FindIndex(item => item.Block?.Id == anchorBlockId && anchorBlockId.HasValue || item.Field?.Id == anchorFieldId && anchorFieldId.HasValue);
            await _viewModel.AddBlockAsync(name.Trim());
            var createdBlock = _viewModel.Blocks.LastOrDefault();
            var createdItem = createdBlock is null ? null : _viewModel.PageItems.FirstOrDefault(item => item.Block?.Id == createdBlock.Id);
            if (createdItem is not null && anchorIndex >= 0)
                await _viewModel.MovePageItemAsync(createdItem, Math.Min(anchorIndex + 1, _viewModel.PageItems.Count - 1));
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }
    private async void OnMovePageItemClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplatePageEditorItem item }) return;
        var pageChoices = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var pageTitle = await DisplayActionSheetAsync("Déplacer vers quelle page ?", "Annuler", null, pageChoices.Select(page => page.Title).ToArray());
        var targetPage = pageChoices.FirstOrDefault(page => page.Title == pageTitle);
        if (targetPage is null) return;
        var movingReference = item.ToPageItem(0);
        bool IsSameItem(UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem entry) =>
            string.Equals(entry.Type, movingReference.Type, StringComparison.OrdinalIgnoreCase) &&
            (item.IsBlock ? entry.BlockId == movingReference.BlockId :
             item.IsStandaloneField ? entry.FieldId == movingReference.FieldId :
             string.Equals(entry.ObjectKey, movingReference.ObjectKey, StringComparison.OrdinalIgnoreCase));
        var targetItems = targetPage.Items.OrderBy(entry => entry.DisplayOrder).Where(entry => !IsSameItem(entry)).ToList();
        string Describe(UltimateManager.Application.Abstractions.DynamicFormTemplatePageItem entry)
        {
            if (string.Equals(entry.Type, "Block", StringComparison.OrdinalIgnoreCase))
                return _viewModel.Blocks.FirstOrDefault(block => block.Id == entry.BlockId)?.Name ?? "Bloc";
            if (string.Equals(entry.Type, "Field", StringComparison.OrdinalIgnoreCase))
                return _viewModel.StandaloneFields.FirstOrDefault(field => field.Id == entry.FieldId)?.Label ?? "Champ";
            return string.Equals(entry.ObjectKey, "agenda", StringComparison.OrdinalIgnoreCase) ? "Agenda" : "Liste";
        }
        var labels = targetItems.Select(Describe).ToList();
        var choices = labels.Select((label, index) => $"Avant : {label} ({index + 1})").Append("À la fin de la page").ToArray();
        var selected = await DisplayActionSheetAsync("Choisir la position", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(selected) || selected == "Annuler") return;
        var targetIndex = selected == "À la fin de la page" ? targetItems.Count : Array.IndexOf(choices, selected);
        if (targetIndex < 0) return;
        try { await _viewModel.MovePageItemToPageAsync(item, targetPage.Id, targetIndex); }
        catch (Exception exception) { await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK"); }
    }
    private async void OnAddBlockFromTemplateSheetClicked(object? sender, EventArgs e)
    {
        try
        {
            var templates = await _viewModel.GetBlockTemplatesAsync();
            if (templates.Count == 0)
            {
                await DisplayAlertAsync("Aucun bloc enregistré", "Vous pourrez enregistrer un bloc depuis son menu « Enregistrer ce bloc ».", "OK");
                return;
            }
            var choices = templates.Select((template, index) => new { Label = $"{template.Template.Name} — {template.Template.BlockName} ({index + 1})", Template = template }).ToList();
            var selected = await DisplayActionSheetAsync("Choisir un bloc enregistré", "Annuler", null, choices.Select(choice => choice.Label).ToArray());
            var choice = choices.FirstOrDefault(item => item.Label == selected);
            if (choice is null) return;
            var anchorBlockId = _insertAnchor?.Block?.Id;
            var anchorFieldId = _insertAnchor?.Field?.Id;
            var anchorIndex = _insertAnchor is null ? -1 : _viewModel.PageItems.ToList().FindIndex(item => (anchorBlockId.HasValue && item.Block?.Id == anchorBlockId) || (anchorFieldId.HasValue && item.Field?.Id == anchorFieldId));
            await _viewModel.AddBlockFromTemplateAsync(choice.Template.Template.Id);
            var createdBlock = _viewModel.Blocks.LastOrDefault();
            var createdItem = createdBlock is null ? null : _viewModel.PageItems.FirstOrDefault(item => item.Block?.Id == createdBlock.Id);
            if (createdItem is not null && anchorIndex >= 0)
                await _viewModel.MovePageItemAsync(createdItem, Math.Min(anchorIndex + 1, _viewModel.PageItems.Count - 1));
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }
    private async void OnAddBlockClicked(object? sender, EventArgs e)
    {
        var action = await DisplayActionSheetAsync("Ajouter un bloc", "Annuler", null, "Créer un bloc vide", "Depuis un bloc enregistré");
        if (action == "Créer un bloc vide")
        {
            var name = await DisplayPromptAsync("Nom du bloc", "Ex. Informations générales", "Créer", "Annuler");
            if (!string.IsNullOrWhiteSpace(name))
                await _viewModel.AddBlockAsync(name.Trim());
            return;
        }

        if (action != "Depuis un bloc enregistré") return;
        var templates = await _viewModel.GetBlockTemplatesAsync();
        if (templates.Count == 0)
        {
            await DisplayAlertAsync("Aucun bloc enregistré", "Vous pourrez enregistrer un bloc depuis son menu « Enregistrer ce bloc ».", "OK");
            return;
        }

        var choices = templates.Select((template, index) => new
        {
            Label = $"{template.Template.Name} — {template.Template.BlockName}",
            Template = template
        }).ToList();
        var selected = await DisplayActionSheetAsync("Choisir un bloc", "Annuler", null, choices.Select(choice => choice.Label).ToArray());
        var choice = choices.FirstOrDefault(item => item.Label == selected);
        if (choice is not null)
            await _viewModel.AddBlockFromTemplateAsync(choice.Template.Template.Id);
    }

    private async void OnEditBlockClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateBlockEditorItem block }) return;
        var name = await DisplayPromptAsync("Nom du bloc", "Nom affiché sur la fiche", "Enregistrer", "Annuler", initialValue: block.Name);
        if (!string.IsNullOrWhiteSpace(name))
            await _viewModel.RenameBlockAsync(block, name);
    }

    private async void OnSaveBlockAsTemplateClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateBlockEditorItem block }) return;
        var name = await DisplayPromptAsync("Enregistrer ce bloc", "Nom du bloc réutilisable", "Enregistrer", "Annuler", block.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _viewModel.SaveBlockAsTemplateAsync(block, name.Trim());
            await DisplayAlertAsync("Bloc enregistré", "Vous pourrez le réutiliser dans vos autres modèles.", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnDeleteBlockClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateBlockEditorItem block } &&
            await DisplayAlertAsync("Supprimer le bloc", $"Supprimer « {block.Name} » ?", "Supprimer", "Annuler"))
            await _viewModel.DeleteBlockAsync(block);
    }

    private async void OnMovePageClicked(object? sender, EventArgs e)
    {
        var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
        if (page is null) return;
        var ordered = _viewModel.Pages.OrderBy(item => item.DisplayOrder).ToList();
        var currentIndex = ordered.FindIndex(item => item.Id == page.Id);
        var otherPages = ordered.Where(item => item.Id != page.Id).ToList();
        var choices = otherPages.Select((item, index) => $"Avant : {item.Title} ({index + 1})").Append("À la fin").ToArray();
        var selected = await DisplayActionSheetAsync($"Déplacer « {page.Title} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(selected) || selected == "Annuler") return;
        var selectedIndex = Array.IndexOf(choices, selected);
        if (selectedIndex < 0) return;
        var targetIndex = selected == "À la fin" ? ordered.Count - 1 : ordered.FindIndex(item => item.Id == otherPages[selectedIndex].Id);
        if (selected != "À la fin" && currentIndex < targetIndex) targetIndex--;
        if (targetIndex < 0 || targetIndex == currentIndex) return;
        await _viewModel.MovePageAsync(page.Id, targetIndex);
    }
    private void OnPageSelected(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: UltimateManager.Application.Abstractions.DynamicFormTemplatePage page })
            _viewModel.SelectPage(page.Id);
    }

    private void OnPageItemDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is not DragGestureRecognizer { BindingContext: TemplatePageEditorItem item }) return;
        if (item.Block is not null)
        {
            e.Data.Properties["template-page-item-kind"] = "Block";
            e.Data.Properties["template-page-item-id"] = item.Block.Id.ToString();
        }
        else if (item.Field is not null)
        {
            e.Data.Properties["template-page-item-kind"] = "Field";
            e.Data.Properties["template-page-item-id"] = item.Field.Id.ToString();
        }
    }

    private async void OnPageItemDrop(object? sender, DropEventArgs e)
    {
        if (sender is not DropGestureRecognizer { BindingContext: TemplatePageEditorItem target } ||
            !e.Data.Properties.TryGetValue("template-page-item-kind", out var rawKind) ||
            !TryGetGuid(e, "template-page-item-id", out var sourceId)) return;

        var kind = rawKind?.ToString();
        var source = kind switch
        {
            "Block" => _viewModel.PageItems.FirstOrDefault(item => item.Block?.Id == sourceId),
            "Field" => _viewModel.PageItems.FirstOrDefault(item => item.Field?.Id == sourceId),
            _ => null
        };
        if (source is null || source == target) return;

        try
        {
            await _viewModel.MovePageItemAsync(source, _viewModel.PageItems.IndexOf(target));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
    }

    private void OnBlockDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is DragGestureRecognizer { BindingContext: TemplateBlockEditorItem block })
            e.Data.Properties["template-block-id"] = block.Id.ToString();
    }

    private async void OnBlockDrop(object? sender, DropEventArgs e)
    {
        if (sender is not DropGestureRecognizer { BindingContext: TemplateBlockEditorItem target } ||
            !TryGetGuid(e, "template-block-id", out var sourceId)) return;
        var source = _viewModel.Blocks.FirstOrDefault(block => block.Id == sourceId);
        if (source is null || source == target) return;

        var sourceIndex = _viewModel.Blocks.IndexOf(source);
        var targetIndex = _viewModel.Blocks.IndexOf(target);
        var offset = sourceIndex < targetIndex ? 1 : -1;
        while (sourceIndex != targetIndex)
        {
            await _viewModel.MoveBlockAsync(source, offset);
            sourceIndex = _viewModel.Blocks.IndexOf(source);
        }
    }

    private void OnFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is DragGestureRecognizer { BindingContext: TemplateFieldEditorItem field } &&
            FindParentBlock(field) is { } block)
        {
            e.Data.Properties["template-field-id"] = field.Id.ToString();
            e.Data.Properties["template-field-block-id"] = block.Id.ToString();
        }
    }

    private async void OnFieldDrop(object? sender, DropEventArgs e)
    {
        if (sender is not DropGestureRecognizer { BindingContext: TemplateFieldEditorItem target } ||
            !TryGetGuid(e, "template-field-id", out var sourceId) ||
            !TryGetGuid(e, "template-field-block-id", out var blockId)) return;

        var block = _viewModel.Blocks.FirstOrDefault(item => item.Id == blockId);
        var source = block?.Fields.FirstOrDefault(field => field.Id == sourceId);
        if (block is null || source is null || source == target || !block.Fields.Contains(target)) return;

        var sourceIndex = block.Fields.IndexOf(source);
        var targetIndex = block.Fields.IndexOf(target);
        var offset = sourceIndex < targetIndex ? 1 : -1;
        while (sourceIndex != targetIndex)
        {
            await _viewModel.MoveFieldAsync(source, block, offset);
            sourceIndex = block.Fields.IndexOf(source);
        }
    }

    private void OnStandaloneFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is DragGestureRecognizer { BindingContext: TemplateFieldEditorItem field })
            e.Data.Properties["template-standalone-field-id"] = field.Id.ToString();
    }

    private async void OnStandaloneFieldDrop(object? sender, DropEventArgs e)
    {
        if (sender is not DropGestureRecognizer { BindingContext: TemplateFieldEditorItem target } ||
            !TryGetGuid(e, "template-standalone-field-id", out var sourceId)) return;

        var source = _viewModel.StandaloneFields.FirstOrDefault(field => field.Id == sourceId);
        if (source is null || source == target) return;

        await _viewModel.MoveStandaloneFieldAsync(source, _viewModel.StandaloneFields.IndexOf(target));
    }

    private static bool TryGetGuid(DropEventArgs e, string key, out Guid value)
    {
        value = Guid.Empty;
        return e.Data.Properties.TryGetValue(key, out var raw) && Guid.TryParse(raw?.ToString(), out value);
    }

    private TemplateBlockEditorItem? FindParentBlock(TemplateFieldEditorItem field) =>
        _viewModel.Blocks.FirstOrDefault(block => block.Fields.Contains(field));
}
