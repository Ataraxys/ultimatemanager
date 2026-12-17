using UltimateManager.Application.Abstractions;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Coordinates legacy JSON backup regeneration from a lossless Infrastructure contact snapshot.
/// </summary>
public interface IClientBackupOrchestrator
{
    Task SaveAfterChangeAsync(CancellationToken cancellationToken = default);
}

internal sealed class SqliteClientBackupOrchestrator : IClientBackupOrchestrator
{
    private readonly IContactBackupRepository _repository;
    private readonly IClientBackupService _backupService;
    private readonly IAutomaticBackupService? _automaticBackupService;
    // Serialize the entire snapshot-to-publication pipeline, not just file writing.
    // Otherwise an older snapshot could wait and overwrite a newer completed backup.
    private readonly SemaphoreSlim _saveGate = new(1, 1);

    public SqliteClientBackupOrchestrator(
        IContactBackupRepository repository,
        IClientBackupService backupService,
        IAutomaticBackupService? automaticBackupService = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _backupService = backupService ?? throw new ArgumentNullException(nameof(backupService));
        _automaticBackupService = automaticBackupService;
    }

    public async Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        await _saveGate.WaitAsync(cancellationToken);
        try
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
            if (_automaticBackupService is not null)
            {
                await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
            }
        }
        finally
        {
            _saveGate.Release();
        }
    }
}
