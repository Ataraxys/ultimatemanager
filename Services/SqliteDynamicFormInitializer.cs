using UltimateManager.Application.Abstractions;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility facade for generic Dynamic Forms initialization.
/// The shared Application port owns the global schema initialization contract.
/// </summary>
internal sealed class SqliteDynamicFormInitializer
{
    private readonly IContactSchemaInitializer _schemaInitializer;

    public SqliteDynamicFormInitializer(IContactSchemaInitializer schemaInitializer)
    {
        _schemaInitializer = schemaInitializer ?? throw new ArgumentNullException(nameof(schemaInitializer));
    }


    internal Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _schemaInitializer.EnsureInitializedAsync(cancellationToken);
}
