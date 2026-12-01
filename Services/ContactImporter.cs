using Microsoft.Maui.ApplicationModel.Communication;
using UltimateManager.Models;
using MauiContacts = Microsoft.Maui.ApplicationModel.Communication.Contacts;

namespace UltimateManager.Services;

public sealed class ContactImporter : IContactImporter
{
    public async Task<IReadOnlyList<Client>> ImportAsync(CancellationToken cancellationToken = default)
    {
        var permission = await Permissions.RequestAsync<Permissions.ContactsRead>();
        if (permission != PermissionStatus.Granted)
        {
            return [];
        }

        var contacts = await MauiContacts.Default.GetAllAsync(cancellationToken);
        var imported = new List<Client>();

        foreach (var contact in contacts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var givenName = contact.GivenName?.Trim() ?? string.Empty;
            var familyName = contact.FamilyName?.Trim() ?? string.Empty;
            var displayName = contact.DisplayName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(givenName) && string.IsNullOrWhiteSpace(familyName))
            {
                var nameParts = displayName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                givenName = nameParts.FirstOrDefault() ?? string.Empty;
                familyName = nameParts.Length > 1 ? nameParts[1] : string.Empty;
            }

            var fullName = $"{givenName} {familyName}".Trim();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                fullName = displayName;
            }

            if (string.IsNullOrWhiteSpace(fullName))
            {
                continue;
            }

            var phone = contact.Phones.FirstOrDefault()?.PhoneNumber?.Trim() ?? string.Empty;
            var email = contact.Emails.FirstOrDefault()?.EmailAddress?.Trim();

            imported.Add(new Client
            {
                Id = Guid.NewGuid(),
                Identity = fullName,
                FirstName = string.IsNullOrWhiteSpace(givenName) ? fullName : givenName,
                LastName = familyName,
                PhoneNumber = phone,
                Email = string.IsNullOrWhiteSpace(email) ? null : email,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        return imported;
    }
}