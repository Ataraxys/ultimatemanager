using UltimateManager.Application.Abstractions;
using UltimateManager.Application.UseCases;
using UltimateManager.Domain.Entities;

internal static class ContactDirectoryTests
{
    public static async Task DelegatesContactOperationsAfterSchemaInitializationAsync()
    {
        var initializer = new RecordingInitializer();
        var repository = new RecordingRepository();
        var deletion = new RecordingDeletion();
        var directory = new ContactDirectory(initializer, repository, deletion);
        var contact = new Contact { Id = Guid.NewGuid(), Identity = "Test" };

        await directory.CreateAsync(contact);
        await directory.GetAllAsync();
        await directory.GetByIdAsync(contact.Id);
        await directory.SearchAsync("test");
        await directory.UpdateAsync(contact);
        await directory.DeleteAsync(contact.Id);

        if (initializer.CallCount != 6)
            throw new InvalidOperationException("Each directory operation must initialize the schema first.");
        if (repository.CreateCount != 1 || repository.ReadCount != 2 || repository.UpdateCount != 1 || repository.SearchCount != 1)
            throw new InvalidOperationException("The contact repository did not receive the expected operations.");
        if (deletion.CallCount != 1 || deletion.LastId != contact.Id)
            throw new InvalidOperationException("Contact deletion was not delegated correctly.");
    }

    public static async Task RejectsInvalidIdentifiersBeforePersistenceAsync()
    {
        var initializer = new RecordingInitializer();
        var repository = new RecordingRepository();
        var deletion = new RecordingDeletion();
        var directory = new ContactDirectory(initializer, repository, deletion);

        await AssertThrowsAsync<ArgumentException>(() => directory.UpdateAsync(new Contact()));
        await AssertThrowsAsync<ArgumentException>(() => directory.DeleteAsync(Guid.Empty));

        if (initializer.CallCount != 0 || repository.UpdateCount != 0 || deletion.CallCount != 0)
            throw new InvalidOperationException("Invalid identifiers must be rejected before persistence.");
    }

    private static async Task AssertThrowsAsync<TException>(Func<Task> operation) where TException : Exception
    {
        try { await operation(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
    }

    private sealed class RecordingInitializer : IContactSchemaInitializer
    {
        public int CallCount { get; private set; }
        public Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingRepository : IContactRepository
    {
        public int CreateCount { get; private set; }
        public int ReadCount { get; private set; }
        public int UpdateCount { get; private set; }
        public int SearchCount { get; private set; }

        public Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult<IReadOnlyList<Contact>>([]);
        }

        public Task<IReadOnlyList<Contact>> GetDirectoryAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult<IReadOnlyList<Contact>>([]);
        }

        public Task<Contact?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult<Contact?>(null);
        }

        public Task<IReadOnlyList<Contact>> GetByIdsAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult<IReadOnlyList<Contact>>([]);
        }

        public Task<Contact> CreateAsync(Contact contact, CancellationToken cancellationToken = default)
        {
            CreateCount++;
            return Task.FromResult(contact);
        }

        public Task<Contact> UpdateAsync(Contact contact, CancellationToken cancellationToken = default)
        {
            UpdateCount++;
            return Task.FromResult(contact);
        }

        public Task<IReadOnlyList<Contact>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
        {
            SearchCount++;
            return Task.FromResult<IReadOnlyList<Contact>>([]);
        }
    }

    private sealed class RecordingDeletion : IContactDeletionRepository
    {
        public int CallCount { get; private set; }
        public Guid LastId { get; private set; }

        public Task DeleteAsync(Guid contactId, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastId = contactId;
            return Task.CompletedTask;
        }
    }
}
