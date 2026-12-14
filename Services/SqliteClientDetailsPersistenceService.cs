using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// MAUI orchestration facade. Transactional persistence is delegated to Infrastructure;
/// backup generation remains an application-level side effect.
/// </summary>
public sealed class SqliteClientDetailsPersistenceService : IClientDetailsPersistenceService
{
    private readonly IContactDetailsRepository _detailsRepository;
    private readonly SqliteClientRepository _clientRepository;
    private readonly IClientBackupService _clientBackupService;
    private readonly IAutomaticBackupService _automaticBackupService;

    public SqliteClientDetailsPersistenceService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IClientBackupService clientBackupService,
        IAutomaticBackupService automaticBackupService)
    {
        _detailsRepository = new SqliteContactDetailsRepository(database, workspaceContext);
        _clientRepository = new SqliteClientRepository(database, workspaceContext);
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

        var savedContact = await _detailsRepository.SaveAsync(
            SqliteClientRepository.Map(client), recordId, fieldValues, cancellationToken);
        var savedClient = SqliteClientRepository.Map(savedContact);
        CopyValues(savedClient, client);

        var workspaceClients = await _clientRepository.GetAllAsync(cancellationToken);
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
