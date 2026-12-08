using UltimateManager.Models.DynamicForms;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class TemplateEditorPage : ContentPage, IQueryAttributable
{
    private readonly TemplateEditorViewModel _viewModel;

    public TemplateEditorPage(TemplateEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    public async void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("id", out var value) || !Guid.TryParse(value?.ToString(), out var id))
        {
            return;
        }

        try
        {
            await _viewModel.LoadAsync(id);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture du modèle impossible", exception.Message, "OK");
            await Shell.Current.GoToAsync("..");
        }
    }

    private async void OnChangeFieldTypeClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field })
        {
            return;
        }

        var fieldTypes = new Dictionary<string, FieldType>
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
            ["Liste déroulante"] = FieldType.Dropdown,
            ["Commentaire"] = FieldType.Comment,
            ["Document"] = FieldType.Document,
            ["Agenda / rendez-vous"] = FieldType.Meetings
        };
        var selected = await DisplayActionSheetAsync("Type de l’élément", "Annuler", null, fieldTypes.Keys.ToArray());
        if (selected is not null && fieldTypes.TryGetValue(selected, out var fieldType))
        {
            await ExecuteSafelyAsync(() => _viewModel.ChangeFieldTypeAsync(field, fieldType), "Modification impossible");
        }
    }

    private async void OnSaveAsTemplateClicked(object? sender, EventArgs e)
    {
        var defaultName = string.IsNullOrWhiteSpace(_viewModel.TemplateName)
            ? "Nouveau modèle"
            : $"Copie de {_viewModel.TemplateName}";
        var name = await DisplayPromptAsync(
            "Sauvegarder comme modèle",
            "Nom du modèle",
            "Sauvegarder",
            "Annuler",
            defaultName);
        if (!string.IsNullOrWhiteSpace(name))
        {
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
    }

    private async void OnMoveFieldDownClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateFieldEditorItem field } && FindParentBlock(field) is { } block)
        {
            await ExecuteSafelyAsync(() => _viewModel.MoveFieldAsync(field, block, 1), "Déplacement impossible");
        }
    }

    private async void OnAddBlockClicked(object? sender, EventArgs e) =>
        await ExecuteSafelyAsync(AddBlockCoreAsync, "Ajout du bloc impossible");

    private async Task AddBlockCoreAsync()
    {
        var action = await DisplayActionSheetAsync(
            "Ajouter un bloc",
            "Annuler",
            null,
            "Créer de zéro",
            "Depuis un modèle");

        if (action == "Créer de zéro")
        {
            var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Ajouter", "Annuler");
            if (!string.IsNullOrWhiteSpace(name)) await _viewModel.AddBlockAsync(name);
            return;
        }

        if (action != "Depuis un modèle") return;

        var templates = await _viewModel.GetBlockTemplatesAsync();
        if (templates.Count == 0)
        {
            await DisplayAlertAsync("Aucun modèle de bloc", "Enregistrez d’abord un bloc avec le bouton « Modèle ».", "OK");
            return;
        }

        var choices = templates.Select((template, index) => new
        {
            Label = $"{template.Template.Name} — {template.Template.BlockName} ({index + 1})",
            Template = template
        }).ToList();
        var selected = await DisplayActionSheetAsync(
            "Choisir un modèle de bloc",
            "Annuler",
            null,
            choices.Select(choice => choice.Label).ToArray());
        var choice = choices.FirstOrDefault(item => item.Label == selected);
        if (choice is not null)
            await _viewModel.AddBlockFromTemplateAsync(choice.Template.Template.Id);
    }

    private async void OnSaveBlockAsTemplateClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateBlockEditorItem block }) return;

        var name = await DisplayPromptAsync(
            "Enregistrer le modèle de bloc",
            "Nom du modèle réutilisable",
            "Enregistrer",
            "Annuler",
            block.Name);
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            await _viewModel.SaveBlockAsTemplateAsync(block, name.Trim());
            await DisplayAlertAsync("Modèle enregistré", "Ce bloc est maintenant disponible dans « Depuis un modèle ».", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnAddFieldClicked(object? sender, EventArgs e)
    {
        try
        {
            if (sender is not Button { BindingContext: TemplateBlockEditorItem block })
            {
                return;
            }

            var fieldTypes = new Dictionary<string, FieldType>
            {
                ["Texte court"] = FieldType.ShortText,
                ["Texte long"] = FieldType.LongText,
                ["Nombre"] = FieldType.Number,
                ["Date"] = FieldType.Date,
                ["Téléphone"] = FieldType.Phone,
                ["Adresse"] = FieldType.Address,
                ["Coordonnées GPS"] = FieldType.GeoPoint,
                ["Agenda / rendez-vous"] = FieldType.Meetings,
                ["Email"] = FieldType.Email,
                ["URL"] = FieldType.Url,
                ["Case à cocher"] = FieldType.Checkbox,
                ["Liste déroulante"] = FieldType.Dropdown,
                ["Commentaire"] = FieldType.Comment,
                ["Document"] = FieldType.Document
            };
            var selected = await DisplayActionSheetAsync("Type d’élément", "Annuler", null, fieldTypes.Keys.ToArray());
            if (selected is null || !fieldTypes.TryGetValue(selected, out var fieldType))
            {
                return;
            }

            var label = await DisplayPromptAsync("Nouvel élément", "Libellé facultatif", "Ajouter", "Annuler");
            if (label is null)
            {
                return;
            }

            await _viewModel.AddFieldAsync(block, label, fieldType);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnBlockNameCompleted(object? sender, EventArgs e)
    {
        if (sender is Entry { BindingContext: TemplateBlockEditorItem block })
        {
            await RenameBlockAsync(block);
        }
    }

    private async void OnBlockNameUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is Entry { BindingContext: TemplateBlockEditorItem block })
        {
            await RenameBlockAsync(block);
        }
    }

    private async void OnFieldOptionsUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is not Entry { BindingContext: TemplateFieldEditorItem field }) return;
        try
        {
            await _viewModel.UpdateFieldOptionsAsync(field, field.OptionsText);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Options invalides", exception.Message, "OK");
        }
    }

    private async void OnFieldRequiredToggled(object? sender, ToggledEventArgs e)
    {
        if (sender is Switch { BindingContext: TemplateFieldEditorItem field } && field.IsRequired != e.Value)
            await ExecuteSafelyAsync(() => _viewModel.UpdateFieldRequiredAsync(field, e.Value), "Modification impossible");
    }

    private async void OnFieldNameCompleted(object? sender, EventArgs e)
    {
        if (sender is Entry { BindingContext: TemplateFieldEditorItem field })
        {
            await RenameFieldAsync(field);
        }
    }

    private async void OnFieldNameUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is Entry { BindingContext: TemplateFieldEditorItem field })
        {
            await RenameFieldAsync(field);
        }
    }

    private Task RenameBlockAsync(TemplateBlockEditorItem block) =>
        ExecuteSafelyAsync(() => _viewModel.RenameBlockAsync(block, block.Name), "Renommage impossible");

    private Task RenameFieldAsync(TemplateFieldEditorItem field) =>
        ExecuteSafelyAsync(() => _viewModel.RenameFieldAsync(field, field.Label), "Renommage impossible");

    private async Task ExecuteSafelyAsync(Func<Task> operation, string title)
    {
        try
        {
            await operation();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(title, exception.Message, "OK");
        }
    }

    private async void OnDeleteBlockClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateBlockEditorItem block } &&
            await DisplayAlertAsync("Supprimer le bloc", $"Supprimer « {block.Name} » ?", "Supprimer", "Annuler"))
        {
            await ExecuteSafelyAsync(() => _viewModel.DeleteBlockAsync(block), "Suppression impossible");
        }
    }

    private async void OnDeleteFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: TemplateFieldEditorItem field })
        {
            return;
        }

        var block = FindParentBlock(field);
        if (block is not null && await DisplayAlertAsync("Supprimer l’élément", $"Supprimer « {field.Label} » ?", "Supprimer", "Annuler"))
        {
            await ExecuteSafelyAsync(() => _viewModel.DeleteFieldAsync(field, block), "Suppression impossible");
        }
    }

    private async void OnMoveBlockUpClicked(object? sender, EventArgs e) => await MoveBlockAsync(sender, -1);
    private async void OnMoveBlockDownClicked(object? sender, EventArgs e) => await MoveBlockAsync(sender, 1);

    private async Task MoveBlockAsync(object? sender, int offset)
    {
        if (sender is Button { BindingContext: TemplateBlockEditorItem block })
        {
            await ExecuteSafelyAsync(() => _viewModel.MoveBlockAsync(block, offset), "Déplacement impossible");
        }
    }

    private async void OnMoveFieldUpClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: TemplateFieldEditorItem field } && FindParentBlock(field) is { } block)
        {
            await ExecuteSafelyAsync(() => _viewModel.MoveFieldAsync(field, block, -1), "Déplacement impossible");
        }
    }

    private TemplateBlockEditorItem? FindParentBlock(TemplateFieldEditorItem field) =>
        _viewModel.Blocks.FirstOrDefault(block => block.Fields.Contains(field));
}
