using UltimateManager.Application.Abstractions;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Coordinates legacy JSON backup regeneration from a lossless Infrastructure contact snapshot.
/// </summary>
internal sealed class SqliteClientBackupOrchestrator
{
    private readonly IContactBackupRepository _repository;
    private readonly IClientBackupService _backupService;

    public SqliteClientBackupOrchestrator(
        IContactBackupRepository repository,
        IClientBackupService backupService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
    }

    public async Task RegenerateAsync(CancellationToken cancellationToken = default)
    {
        var snapshots = await _repository.GetWorkspaceContactsAsync(cancellationToken);
        var clients = snapshots.Select(snapshot => new Client
        {
            Id = snapshot.Id,
            WorkspaceId = snapshot.WorkspaceId,
            Identity = snapshot.Identity,
            FirstName = snapshot.FirstName,
            LastName = snapshot.LastName,
            TagsJson = snapshot.TagsJson,
            PhoneNumber = snapshot.PhoneNumber,
            Email = snapshot.Email,
            Address = snapshot.Address,
            PostalCode = snapshot.PostalCode,
            City = snapshot.City,
            Country = snapshot.Country,
            Latitude = snapshot.Latitude,
            Longitude = snapshot.Longitude,
            Comment = snapshot.Comment,
            CreatedAt = snapshot.CreatedAt,
            UpdatedAt = snapshot.UpdatedAt
        }).ToList();

        await _backupService.RegenerateAsync(clients, cancellationToken);
    }
}
