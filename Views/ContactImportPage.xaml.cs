using System.Collections.ObjectModel;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.Views;

public partial class ContactImportPage : ContentPage
{
    private readonly IContactImporter _importer;
    private readonly IClientService _clientService;
    private readonly IDynamicFormQueryService _dynamicFormQueryService;
    private readonly IClientDynamicFormCreationService _clientDynamicFormCreationService;
    private readonly DynamicFieldValueSerializer _serializer;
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
        IDynamicFormQueryService dynamicFormQueryService,
        IClientDynamicFormCreationService clientDynamicFormCreationService,
        DynamicFieldValueSerializer serializer,
        IAutomaticBackupService automaticBackupService)
    {
        InitializeComponent();
        _importer = importer;
        _clientService = clientService;
        _dynamicFormQueryService = dynamicFormQueryService;
        _clientDynamicFormCreationService = clientDynamicFormCreationService;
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
                var templates = await _dynamicFormQueryService.GetTemplatesAsync();
                foreach (var template in templates.Where(item => string.Equals(item.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase)))
                    AvailableTemplates.Add(template.Template);
                SelectedTemplate = AvailableTemplates.FirstOrDefault(template => template.IsSystem) ?? AvailableTemplates.FirstOrDefault();
                _templatesLoaded = true;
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

    private async void OnLoadContactsClicked(object? sender, EventArgs e)
    {
        if (IsImporting || Contacts.Count > 0)
            return;

        try
        {
            IsImporting = true;
            OnPropertyChanged(nameof(IsNotBusy));
            var contacts = await _importer.ImportAsync();
            foreach (var contact in contacts)
                Contacts.Add(new ImportContactItem(contact));

            if (contacts.Count == 0)
                await DisplayAlertAsync("Aucun contact", "Aucun contact n’a été trouvé ou l’accès aux contacts n’a pas été autorisé.", "OK");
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

        var importedCount = 0;
        try
        {
            IsImporting = true;
            OnPropertyChanged(nameof(IsNotBusy));
            var existingClients = await _clientService.GetAllAsync();
            var selectedTemplate = SelectedTemplate is null
                ? throw new InvalidOperationException("Sélectionnez un modèle de fiche avant l’importation.")
                : await _dynamicFormQueryService.GetTemplateAsync(SelectedTemplate.Id)
                    ?? throw new InvalidOperationException("Le modèle sélectionné n’est plus disponible.");

            foreach (var importedClient in selectedContacts)
            {
                var duplicate = FindDuplicate(existingClients, importedClient);
                if (duplicate is null)
                {
                    var draft = selectedTemplate;
                    var values = new Dictionary<Guid, string>();
                    // Imported values must resolve against the complete template structure,
                    // including standalone fields that are not owned by a block.
                    var fields = draft.Blocks.SelectMany(block => block.Fields)
                        .Concat(draft.StandaloneFields)
                        .ToList();
                    var addressField = fields.FirstOrDefault(field => field.FieldType == FieldType.Address);
                    if (addressField is not null)
                    {
                        var addressValue = new AddressValue { Address = BuildAddress(importedClient) };
                        if (importedClient.Latitude is double latitude &&
                            importedClient.Longitude is double longitude &&
                            double.IsFinite(latitude) && double.IsFinite(longitude) &&
                            latitude is >= -90 and <= 90 &&
                            longitude is >= -180 and <= 180)
                        {
                            addressValue.Location = new GeoPointValue
                            {
                                Latitude = latitude,
                                Longitude = longitude
                            };
                        }

                        values[addressField.Id] = _serializer.Serialize(addressValue);
                    }
                    var phoneField = fields.FirstOrDefault(field => field.FieldType == FieldType.Phone);
                    if (phoneField is not null && !string.IsNullOrWhiteSpace(importedClient.PhoneNumber))
                        values[phoneField.Id] = _serializer.Serialize(new PhoneNumberValue { Number = importedClient.PhoneNumber, IsPrimary = true });
                    var emailField = fields.FirstOrDefault(field => field.FieldType == FieldType.Email);
                    if (emailField is not null && !string.IsNullOrWhiteSpace(importedClient.Email))
                        values[emailField.Id] = _serializer.Serialize(new TextValue { Text = importedClient.Email });

                    await _clientDynamicFormCreationService.CreateClientWithDraftAsync(
                        importedClient,
                        draft,
                        values);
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
                existingClients = existingClients
                    .Select(client => client.Id == duplicate.Id ? duplicate : client)
                    .ToList();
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
            var progress = importedCount == 0
                ? "Aucun contact n’a été importé."
                : $"{importedCount} contact(s) ont été traités avant l’erreur. Vérifiez le répertoire avant de relancer l’import.";
            await DisplayAlertAsync("Importation interrompue", $"{progress}\n\n{exception.Message}", "OK");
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
        var normalizedPhone = NormalizePhone(importedClient.PhoneNumber);
        if (normalizedPhone.Length > 0)
        {
            var duplicateByPhone = clients.FirstOrDefault(client =>
            {
                var existingPhone = NormalizePhone(client.PhoneNumber);
                return existingPhone.Length > 0 &&
                       string.Equals(existingPhone, normalizedPhone, StringComparison.Ordinal);
            });

            if (duplicateByPhone is not null)
                return duplicateByPhone;
        }

        var normalizedEmail = importedClient.Email?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedEmail))
            return null;

        return clients.FirstOrDefault(client =>
            !string.IsNullOrWhiteSpace(client.Email) &&
            string.Equals(client.Email.Trim(), normalizedEmail, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizePhone(string? phoneNumber) =>
        new((phoneNumber ?? string.Empty).Where(char.IsDigit).ToArray());
}