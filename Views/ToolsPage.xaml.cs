using System.Text.Json;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.Views;

public partial class ToolsPage : ContentPage
{
    private readonly IClientBackupService _clientBackupService;
    private readonly ICompleteBackupService _completeBackupService;
    private readonly IClientService _clientService;
    private readonly IAutomaticBackupService _automaticBackupService;

    public ToolsPage(
        IClientBackupService clientBackupService,
        ICompleteBackupService completeBackupService,
        IClientService clientService,
        IAutomaticBackupService automaticBackupService)
    {
        InitializeComponent();
        _clientBackupService = clientBackupService;
        _completeBackupService = completeBackupService;
        _clientService = clientService;
        _automaticBackupService = automaticBackupService;
    }

    private async void OnToolTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Border border || string.IsNullOrWhiteSpace(border.AutomationId))
            return;

        switch (border.AutomationId)
        {
            case "appearance":
                await Shell.Current.GoToAsync("AppearancePage");
                break;
            case "phone-import":
                await Shell.Current.GoToAsync("ContactImportPage");
                break;
            case "templates":
                await Shell.Current.GoToAsync("TemplatesPage");
                break;
            case "backup-import":
                await ImportBackupAsync();
                break;
            case "backup-create":
                await CreateBackupAsync();
                break;
        }
    }

    private async Task CreateBackupAsync()
    {
        try
        {
            await _completeBackupService.CreateAndShareAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde", $"La sauvegarde a échoué : {exception.Message}", "OK");
        }
    }

    private async Task ImportBackupAsync()
    {
        IReadOnlyList<Client> importedClients;
        try
        {
            importedClients = await _clientBackupService.PickAndReadAsync();
        }
        catch (JsonException)
        {
            await DisplayAlertAsync("Importation", "Le fichier sélectionné n’est pas une sauvegarde valide.", "OK");
            return;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Importation", $"Impossible de lire ce fichier : {exception.Message}", "OK");
            return;
        }

        if (importedClients.Count == 0)
        {
            await DisplayAlertAsync("Importation", "Aucun contact trouvé dans ce fichier.", "OK");
            return;
        }

        var importedCount = 0;
        try
        {
            var existingClients = await _clientService.GetAllAsync();
            foreach (var importedClient in importedClients)
            {
                var duplicate = FindDuplicate(existingClients, importedClient);
                if (duplicate is null)
                {
                    importedClient.Id = importedClient.Id == Guid.Empty ? Guid.NewGuid() : importedClient.Id;
                    await _clientService.CreateAsync(importedClient);
                    existingClients = existingClients.Append(importedClient).ToList();
                    importedCount++;
                    continue;
                }

                if (!await DisplayAlertAsync("Contact déjà présent",
                        $"{importedClient.FullName} existe déjà. Remplacer ses informations ?",
                        "Remplacer", "Ignorer"))
                    continue;

                importedClient.Id = duplicate.Id;
                importedClient.UpdatedAt = DateTime.UtcNow;
                await _clientService.UpdateAsync(importedClient);
                existingClients = existingClients
                    .Select(client => client.Id == duplicate.Id ? importedClient : client)
                    .ToList();
                importedCount++;
            }

            if (importedCount > 0)
                await _automaticBackupService.SaveAfterChangeAsync();

            await DisplayAlertAsync("Importation terminée", $"{importedCount} contact(s) traité(s).", "OK");
        }
        catch (Exception exception)
        {
            var detail = importedCount == 0
                ? "Aucun contact n’a été importé."
                : $"{importedCount} contact(s) ont été traités avant l’erreur. Vérifiez le répertoire avant de relancer l’import.";
            await DisplayAlertAsync("Importation interrompue", $"{detail}\n\n{exception.Message}", "OK");
        }
    }

    private static Client? FindDuplicate(IEnumerable<Client> clients, Client importedClient)
    {
        if (importedClient.Id != Guid.Empty)
        {
            var byId = clients.FirstOrDefault(client => client.Id == importedClient.Id);
            if (byId is not null)
                return byId;
        }

        if (!string.IsNullOrWhiteSpace(importedClient.PhoneNumber))
        {
            var normalizedPhone = NormalizePhone(importedClient.PhoneNumber);
            if (!string.IsNullOrWhiteSpace(normalizedPhone))
            {
                var byPhone = clients.FirstOrDefault(client =>
                    NormalizePhone(client.PhoneNumber) == normalizedPhone);
                if (byPhone is not null)
                    return byPhone;
            }
        }

        if (!string.IsNullOrWhiteSpace(importedClient.Email))
        {
            var normalizedEmail = importedClient.Email.Trim();
            return clients.FirstOrDefault(client =>
                string.Equals(client.Email?.Trim(), normalizedEmail, StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    private static string NormalizePhone(string phoneNumber) =>
        new(phoneNumber.Where(char.IsDigit).ToArray());
}