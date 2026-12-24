namespace UltimateManager.Application.Abstractions;

/// <summary>Creates built-in list presets on demand without saving them to the user's template catalog.</summary>
public interface IListPresetService
{
    Task<ListPresetResult> GetOrCreateAgendaHistoryAsync(Guid contactId, CancellationToken cancellationToken = default);
}

public sealed record ListPresetResult(ListDefinition Definition, bool Created);
