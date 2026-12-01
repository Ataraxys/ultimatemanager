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
    private readonly IDynamicFormService _dynamicFormService;
    private readonly DynamicFieldValueSerializer _serializer;

    public ObservableCollection<ImportContactItem> Contacts { get; } = [];

    public bool IsImporting { get; private set; }

    public bool IsNotBusy => !IsImporting;

    public ContactImportPage(
        IContactImporter importer,
        IClientService clientService,
        IDynamicFormService dynamicFormService,
        DynamicFieldValueSerializer serializer)
    {
        InitializeComponent();
        _importer = importer;
        _clientService = clientService;
        _dynamicFormService = dynamicFormService;
        _serializer = serializer;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Contacts.Count > 0 || IsImporting)
        {
            return;
        }

        try
        {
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
            var importedCount = 0;

            foreach (var importedClient in selectedContacts)
            {
                var duplicate = FindDuplicate(existingClients, importedClient);
                if (duplicate is null)
                {
                    var draft = CreatePhoneContactTemplate();
                    var addressField = draft.Blocks
                        .SelectMany(block => block.Fields)
                        .Single(field => field.FieldType == FieldType.Address);
                    var values = new Dictionary<Guid, string>
                    {
                        [addressField.Id] = _serializer.Serialize(new AddressValue
                        {
                            Address = BuildAddress(importedClient)
                        })
                    };

                    await _dynamicFormService.CreateClientWithDraftAsync(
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

                if (!string.IsNullOrWhiteSpace(importedClient.Address))
                {
                    duplicate.Address = importedClient.Address;
                    duplicate.PostalCode = importedClient.PostalCode;
                    duplicate.City = importedClient.City;
                    duplicate.Country = importedClient.Country;
                }

                duplicate.UpdatedAt = DateTime.UtcNow;
                await _clientService.UpdateAsync(duplicate);
                importedCount++;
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

    private static TemplateDefinition CreatePhoneContactTemplate()
    {
        var addressBlockId = Guid.NewGuid();
        var notesBlockId = Guid.NewGuid();

        return new TemplateDefinition
        {
            Template = new EntityTemplate
            {
                Id = Guid.Empty,
                Name = "Contact téléphone",
                EntityType = "Client"
            },
            Blocks =
            [
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition
                    {
                        Id = addressBlockId,
                        Name = "Point de départ",
                        DisplayOrder = 0
                    },
                    Fields =
                    [
                        new FieldDefinition
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = addressBlockId,
                            Label = "Adresse",
                            FieldType = FieldType.Address,
                            DisplayOrder = 0
                        }
                    ]
                },
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition
                    {
                        Id = notesBlockId,
                        Name = "Notes",
                        DisplayOrder = 1
                    },
                    Fields =
                    [
                        new FieldDefinition
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = notesBlockId,
                            Label = "Commentaire",
                            FieldType = FieldType.Comment,
                            DisplayOrder = 0
                        }
                    ]
                }
            ]
        };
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