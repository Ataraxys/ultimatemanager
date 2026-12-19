using UltimateManager.Application.Abstractions;
using UltimateManager.Application.UseCases;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// MAUI orchestration facade. Contact persistence is coordinated by an Application use case;
/// portable backup creation is an explicit user action from the home screen.
/// </summary>
public sealed class SqliteClientDetailsPersistenceService : IClientDetailsPersistenceService
{
    private readonly SaveContactDetails _saveContactDetails;
    private readonly IClientBackupOrchestrator _backupOrchestrator;

    public SqliteClientDetailsPersistenceService(
        SaveContactDetails saveContactDetails,
        IClientBackupOrchestrator backupOrchestrator)
    {
        _saveContactDetails = saveContactDetails ?? throw new ArgumentNullException(nameof(saveContactDetails));
        _backupOrchestrator = backupOrchestrator ?? throw new ArgumentNullException(nameof(backupOrchestrator));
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
            ClientContactMapper.Map(client), recordId, fieldValues, cancellationToken);
        var savedClient = ClientContactMapper.Map(savedContact);
        CopyValues(savedClient, client);

        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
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
