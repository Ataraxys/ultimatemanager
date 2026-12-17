using UltimateManager.Application.Abstractions;
using UltimateManager.Application.UseCases;
using UltimateManager.Domain.Entities;

internal static class ContactDetailsUseCaseTests
{
    public static async Task PersistsForActiveWorkspaceAsync()
    {
        var workspaceId = Guid.NewGuid();
        var contact = new Contact
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            Identity = "Test contact"
        };
        var repository = new RecordingContactDetailsRepository();
        var useCase = new SaveContactDetails(repository, new TestWorkspaceContext(workspaceId));
        var recordId = Guid.NewGuid();
        var values = new Dictionary<Guid, string> { [Guid.NewGuid()] = "\"value\"" };

        var result = await useCase.ExecuteAsync(contact, recordId, values);

        if (!ReferenceEquals(contact, result))
            throw new InvalidOperationException("The use case must return the persisted contact.");
        if (repository.CallCount != 1 || repository.RecordId != recordId)
            throw new InvalidOperationException("The repository was not called with the expected record.");
        if (repository.FieldValues is null || repository.FieldValues.Count != 1)
            throw new InvalidOperationException("Dynamic field values were not forwarded.");
    }

    public static async Task RejectsCrossWorkspaceContactAsync()
    {
        var repository = new RecordingContactDetailsRepository();
        var useCase = new SaveContactDetails(repository, new TestWorkspaceContext(Guid.NewGuid()));
        var contact = new Contact { Id = Guid.NewGuid(), WorkspaceId = Guid.NewGuid() };

        try
        {
            await useCase.ExecuteAsync(contact, Guid.NewGuid(), new Dictionary<Guid, string>());
            throw new InvalidOperationException("A cross-workspace contact should have been rejected.");
        }
        catch (InvalidOperationException exception) when (
            exception.Message == "The contact does not belong to the active workspace.")
        {
            if (repository.CallCount != 0)
                throw new InvalidOperationException("The repository must not be called for a cross-workspace contact.");
        }
    }

    private sealed class TestWorkspaceContext(Guid workspaceId) : IWorkspaceContext
    {
        public Guid WorkspaceId { get; } = workspaceId;
        public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingContactDetailsRepository : IContactDetailsRepository
    {
        public int CallCount { get; private set; }
        public Guid RecordId { get; private set; }
        public IReadOnlyDictionary<Guid, string>? FieldValues { get; private set; }

        public Task<Contact> SaveAsync(
            Contact contact,
            Guid recordId,
            IReadOnlyDictionary<Guid, string> fieldValues,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            RecordId = recordId;
            FieldValues = fieldValues;
            return Task.FromResult(contact);
        }
    }
}
