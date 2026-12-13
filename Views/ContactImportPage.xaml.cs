using System.Collections.ObjectModel;
using UltimateManager.Application.DynamicForms;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.Views;

public partial class ContactImportPage : ContentPage
{
    private readonly IContactImporter _importer;
    private readonly IClientService _clientService;
    private readonly IDynamicFormQueries _dynamicFormQueries;
    private readonly IDynamicFormCommands _dynamicFormCommands;
    private readonly IDynamicFieldValueSerializer _serializer;
    private readonly IAutomaticBackupService _automaticBackupService;

    public ObservableCollection<ImportContactItem> Contacts { get; } = [];

    public ObservableCollection<EntityTemplate> AvailableTemplates { get; } = [];

    private EntityTemplate? _selectedTemplate;
    private bool _templatesLoaded;
    public EntityTemplate? SelectedTemplate
    {
        get => _selectedTemplate;
        set { _selectedTemplate = value; OnPropertyChanged(); }
    }

    public bool IsImporting { get; private set; }

    public bool IsNotBusy => !IsImporting;

    public ContactImportPage(
        IContactImporter importer,
        IClientService clientService,
        IDynamicFormQueries dynamicFormQueries,
        IDynamicFormCommands dynamicFormCommands,
        IDynamicFieldValueSerializer serializer,
        IAutomaticBackupService automaticBackupService)
    {
        InitializeComponent();
        _importer = importer;
        _clientService = clientService;
        _dynamicFormQueries = dynamicFormQueries;
        _dynamicFormCommands = dynamicFormCommands;
        _serializer = serializer;
        _automaticBackupService = automaticBackupService;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            if (!_templatesLoaded)
            {
                var templates = await _dynamicFormQueries.GetTemplatesAsync();
                foreach (var template in templates.Where(item => string.Equals(item.EntityType, "Client", StringComparison.OrdinalIgnoreCase)))
                {
                    AvailableTemplates.Add(new EntityTemplate
                    {
                        Id = template.Id,
                        WorkspaceId = template.WorkspaceId,
                        Name = template.Name,
                        EntityType = template.EntityType,
                        OwnerClientId = template.OwnerClientId,
                        IsSystem = template.IsSystem,
                        IsReusable = template.IsReusable
                    });
                }
                SelectedTemplate = AvailableTemplates.FirstOrDefault(template => template.IsSystem) ?? AvailableTemplates.FirstOrDefault();
                _templatesLoaded = true;
            }
            if (Contacts.Count > 0 || IsImporting) return;

            IsImporting = true;
            OnPropertyChanged(nameof(IsNotBusy));
            var contacts = await _importer.ImportAsync();
            foreach (var contact in contacts)
            {
                Contacts.Add(new ImportContactItem(contact));
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Importation impossible", exception.Message, "OK");
        }
        finally
        {
            IsImporting = false;
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    private void OnToggleAllClicked(object? sender, EventArgs e)
    {
        var select = Contacts.Any(contact => !contact.IsSelected);
        foreach (var contact in Contacts)
        {
            contact.IsSelected = select;
        }

        ContactsView.InvalidateMeasure();
    }

    private async void OnImportClicked(object? sender, EventArgs e)
    {
        if (IsImporting)
        {
            return;
        }

        var selectedContacts = Contacts.Where(contact => contact.IsSelected).Select(contact => contact.Client).ToList();
        if (selectedContacts.Count == 0)
        {
            await DisplayAlertAsync("Importation", "Sélectionnez au moins un contact.", "OK");
            return;
        }

        try
        {
            IsImporting = true;
            OnPropertyChanged(nameof(IsNotBusy));
            var existingClients = await _clientService.GetAllAsync();
            var selectedTemplate = SelectedTemplate is null
                ? throw new InvalidOperationException("Sélectionnez un modèle de fiche avant l’importation.")
                : await _dynamicFormQueries.GetTemplateAsync(SelectedTemplate.Id)
                    ?? throw new InvalidOperationException("Le modèle sélectionné n’est plus disponible.");
            var importedCount = 0;

            foreach (var importedClient in selectedContacts)
            {
                var duplicate = FindDuplicate(existingClients, importedClient);
                if (duplicate is null)
                {
                    var draftBlocks = selectedTemplate.Blocks.Select(block => new DynamicDraftBlockInput(
                        block.Name,
                        block.DisplayOrder,
                        block.Fields.Select(field => new DynamicDraftFieldInput(
                            field.Id,
                            field.LogicalId,
                            field.Label,
                            field.FieldType,
                            field.DisplayOrder,
                            field.OptionsJson)).ToArray())).ToArray();
                    var values = new Dictionary<Guid, string>();
                    var fields = selectedTemplate.Blocks.SelectMany(block => block.Fields).ToList();
                    var addressField = fields.FirstOrDefault(field => field.FieldType == FieldType.Address);
                    if (addressField is not null)
                        values[addressField.Id] = _serializer.Serialize(new AddressValue { Address = BuildAddress(importedClient) });
                    var phoneField = fields.FirstOrDefault(field => field.FieldType == FieldType.Phone);
                    if (phoneField is not null && !string.IsNullOrWhiteSpace(importedClient.PhoneNumber))
                        values[phoneField.Id] = _serializer.Serialize(new PhoneNumberValue { Number = importedClient.PhoneNumber, IsPrimary = true });
                    var emailField = fields.FirstOrDefault(field => field.FieldType == FieldType.Email);
                    if (emailField is not null && !string.IsNullOrWhiteSpace(importedClient.Email))
                        values[emailField.Id] = _serializer.Serialize(new TextValue { Text = importedClient.Email });

                    await _dynamicFormCommands.CreateClientWithDraftAsync(importedClient, draftBlocks, values);
                    existingClients = existingClients.Append(importedClient).ToList();
                    importedCount++;
                    continue;
                }

                var update = await DisplayAlertAsync(
                    "Contact déjà présent",
                    $"{importedClient.FullName} existe déjà. Mettre à jour ses coordonnées principales ?",
                    "Mettre à jour",
                    "Ignorer");
                if (!update)
                {
                    continue;
                }

                duplicate.Identity = importedClient.FullName;
                duplicate.FirstName = importedClient.FirstName;
                duplicate.LastName = importedClient.LastName;
                if (!string.IsNullOrWhiteSpace(importedClient.PhoneNumber))
                {
                    duplicate.PhoneNumber = importedClient.PhoneNumber;
                }

                if (!string.IsNullOrWhiteSpace(importedClient.Email))
                {
                    duplicate.Email = importedClient.Email;
                }

                duplicate.UpdatedAt = DateTime.UtcNow;
                await _clientService.UpdateAsync(duplicate);
                importedCount++;
            }

            if (importedCount > 0)
            {
                await _automaticBackupService.SaveAfterChangeAsync();
            }

            await DisplayAlertAsync("Importation terminée", $"{importedCount} contact(s) traité(s).", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Importation interrompue", exception.Message, "OK");
        }
        finally
        {
            IsImporting = false;
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    private static string BuildAddress(Client client) =>
        string.Join(", ", new[]
        {
            client.Address,
            string.Join(" ", new[] { client.PostalCode, client.City }.Where(value => !string.IsNullOrWhiteSpace(value))),
            client.Country
        }.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static Client? FindDuplicate(IEnumerable<Client> clients, Client importedClient)
    {
        if (string.IsNullOrWhiteSpace(importedClient.PhoneNumber))
        {
            return clients.FirstOrDefault(client =>
                !string.IsNullOrWhiteSpace(importedClient.Email) &&
                string.Equals(client.Email, importedClient.Email, StringComparison.OrdinalIgnoreCase));
        }

        var normalizedPhone = NormalizePhone(importedClient.PhoneNumber);
        return clients.FirstOrDefault(client => NormalizePhone(client.PhoneNumber) == normalizedPhone);
    }

    private static string NormalizePhone(string phoneNumber) =>
        new(phoneNumber.Where(char.IsDigit).ToArray());
}