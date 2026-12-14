using UltimateManager.Application.Abstractions;
using UltimateManager.Application.UseCases;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// MAUI orchestration facade. Contact persistence is coordinated by an Application use case;
/// backup generation remains an application-host side effect.
/// </summary>
public sealed class SqliteClientDetailsPersistenceService : IClientDetailsPersistenceService
{
    private readonly SaveContactDetails _saveContactDetails;
    private readonly IContactRepository _contactRepository;
    private readonly IClientBackupService _clientBackupService;
    private readonly IAutomaticBackupService _automaticBackupService;

    public SqliteClientDetailsPersistenceService(
        SaveContactDetails saveContactDetails,
        IContactRepository contactRepository,
        IClientBackupService clientBackupService,
        IAutomaticBackupService automaticBackupService)
    {
        _saveContactDetails = saveContactDetails ?? throw new ArgumentNullException(nameof(saveContactDetails));
        _contactRepository = contactRepository ?? throw new ArgumentNullException(nameof(contactRepository));
        _clientBackupService = clientBackupService ?? throw new ArgumentNullException(nameof(clientBackupService));
        _automaticBackupService = automaticBackupService ?? throw new ArgumentNullException(nameof(automaticBackupService));
    }

    public async Task SaveAsync(
        Client client,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(fieldValues);

        var savedContact = await _saveContactDetails.ExecuteAsync(
            SqliteClientRepository.Map(client), recordId, fieldValues, cancellationToken);
        var savedClient = SqliteClientRepository.Map(savedContact);
        CopyValues(savedClient, client);

        var workspaceContacts = await _contactRepository.GetAllAsync(cancellationToken);
        var workspaceClients = workspaceContacts.Select(SqliteClientRepository.Map).ToList();
        await _clientBackupService.RegenerateAsync(workspaceClients, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    private static void CopyValues(Client source, Client target)
    {
        target.WorkspaceId = source.WorkspaceId;
        target.Identity = source.Identity;
        target.FirstName = source.FirstName;
        target.LastName = source.LastName;
        target.TagsJson = source.TagsJson;
        target.PhoneNumber = source.PhoneNumber;
        target.Email = source.Email;
        target.Address = source.Address;
        target.PostalCode = source.PostalCode;
        target.City = source.City;
        target.Country = source.Country;
        target.Latitude = source.Latitude;
        target.Longitude = source.Longitude;
        target.Comment = source.Comment;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
    }
}
