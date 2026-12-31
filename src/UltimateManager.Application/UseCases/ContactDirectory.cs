using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Application boundary for workspace-scoped contact directory operations.
/// Presentation models and backup side effects deliberately remain outside this use case.
/// </summary>
public sealed class ContactDirectory
{
    private readonly IContactSchemaInitializer _schemaInitializer;
    private readonly IContactRepository _contacts;
    private readonly IContactDeletionRepository _deletion;

    public ContactDirectory(
        IContactSchemaInitializer schemaInitializer,
        IContactRepository contacts,
        IContactDeletionRepository deletion)
    {
        _schemaInitializer = schemaInitializer ?? throw new ArgumentNullException(nameof(schemaInitializer));
        _contacts = contacts ?? throw new ArgumentNullException(nameof(contacts));
        _deletion = deletion ?? throw new ArgumentNullException(nameof(deletion));
    }

    public async Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.GetAllAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0) return [];

        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.GetByIdsAsync(distinctIds, cancellationToken);
    }

    public async Task<IReadOnlyList<Contact>> GetDirectoryAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.GetDirectoryAsync(cancellationToken);
    }

    public async Task<Contact?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.GetByIdAsync(id, cancellationToken);
    }

    public async Task<Contact> CreateAsync(Contact contact, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.CreateAsync(contact, cancellationToken);
    }

    public async Task<Contact> UpdateAsync(Contact contact, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        if (contact.Id == Guid.Empty)
            throw new ArgumentException("A contact identifier is required.", nameof(contact));

        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.UpdateAsync(contact, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A contact identifier is required.", nameof(id));

        await EnsureInitializedAsync(cancellationToken);
        await _deletion.DeleteAsync(id, cancellationToken);
    }

    public async Task<IReadOnlyList<Contact>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _contacts.SearchAsync(searchText ?? string.Empty, cancellationToken);
    }

    private Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _schemaInitializer.EnsureInitializedAsync(cancellationToken);
}
