using System.Text.Json;
using UltimateManager.Application.Abstractions;

namespace UltimateManager.Infrastructure.Persistence.Lists;

/// <summary>
/// Materializes source occurrences as dynamic-form records. Only mapped fields are
/// refreshed; user-entered notes, documents, URLs and other custom fields are retained.
/// </summary>
public sealed class ListSynchronizationService : IListSynchronizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IListRepository _listRepository;
    private readonly IReadOnlyDictionary<string, IListDataSourceProvider> _providers;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;
    private readonly IDynamicFormRecordRepository _recordRepository;
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    public ListSynchronizationService(
        IListRepository listRepository,
        IEnumerable<IListDataSourceProvider> providers,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormRecordRepository recordRepository)
    {
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        ArgumentNullException.ThrowIfNull(providers);
        _providers = providers.ToDictionary(provider => provider.Key, StringComparer.OrdinalIgnoreCase);
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
        _recordRepository = recordRepository ?? throw new ArgumentNullException(nameof(recordRepository));
    }

    public async Task<ListSynchronizationResult> SynchronizeAsync(
        Guid listId,
        Guid? contextEntityId = null,
        string? contextEntityType = null,
        CancellationToken cancellationToken = default)
    {
        await _syncGate.WaitAsync(cancellationToken);
        try
        {
            var list = await _listRepository.GetByIdAsync(listId, cancellationToken)
                ?? throw new InvalidOperationException("La liste demandée n’existe pas dans l’espace de travail actif.");
            if (!list.IsEnabled)
                return new ListSynchronizationResult(list.Id, 0, 0, 0, 0);
            if (string.IsNullOrWhiteSpace(list.DataSourceKey))
                throw new InvalidOperationException("Cette liste n’est pas reliée à une source de données.");
            if (!_providers.TryGetValue(list.DataSourceKey, out var provider))
                throw new InvalidOperationException($"La source « {list.DataSourceKey} » n’est pas disponible.");

            var template = await _templateCatalog.GetByIdAsync(list.RecordTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle de fiche associé à la liste est introuvable.");
            var fieldIds = template.Blocks.SelectMany(block => block.Fields)
                .Concat(template.StandaloneFields ?? [])
                .Select(field => field.Id)
                .ToHashSet();

            var mappings = DeserializeMappings(list.FieldMappingsJson);
            if (mappings.Any(mapping => mapping.FieldDefinitionId == Guid.Empty ||
                                        !fieldIds.Contains(mapping.FieldDefinitionId) ||
                                        string.IsNullOrWhiteSpace(mapping.SourceFieldKey)))
                throw new InvalidOperationException("Le mapping de la liste référence un champ ou une clé source invalide.");
            if (mappings.Select(mapping => mapping.FieldDefinitionId).Distinct().Count() != mappings.Count)
                throw new InvalidOperationException("Un champ de fiche ne peut être alimenté que par une seule clé source.");

            var providerKey = provider.Key.Trim().ToLowerInvariant();
            var occurrences = await provider.GetOccurrencesAsync(
                new ListDataSourceQuery(list.CriteriaJson, contextEntityId, contextEntityType),
                cancellationToken);
            var allOccurrences = await provider.GetOccurrencesAsync(
                new ListDataSourceQuery("{}", contextEntityId, contextEntityType, IgnoreCriteria: true),
                cancellationToken);
            var allSourceKeys = allOccurrences
                .Select(occurrence => providerKey + "|" + occurrence.SourceOccurrenceId)
                .ToHashSet(StringComparer.Ordinal);
            var existingLinks = await _listRepository.GetSourceLinksAsync(list.Id, cancellationToken);
            var existingByOccurrence = existingLinks.ToDictionary(
                link => link.DataSourceKey.Trim().ToLowerInvariant() + "|" + link.SourceOccurrenceId,
                StringComparer.Ordinal);
            var currentOccurrenceKeys = new HashSet<string>(StringComparer.Ordinal);

            var created = 0;
            var updated = 0;
            var pendingLinks = new List<ListRecordSourceLink>();
            foreach (var occurrence in occurrences)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(occurrence.SourceOccurrenceId))
                    throw new InvalidOperationException("Le fournisseur de données a retourné une occurrence sans identifiant stable.");

                var occurrenceKey = providerKey + "|" + occurrence.SourceOccurrenceId;
                if (!currentOccurrenceKeys.Add(occurrenceKey))
                    throw new InvalidOperationException("Le fournisseur de données a retourné deux fois la même occurrence.");

                var values = new Dictionary<Guid, string>();
                foreach (var mapping in mappings)
                {
                    if (!occurrence.Values.TryGetValue(mapping.SourceFieldKey, out var sourceValue) ||
                        string.IsNullOrWhiteSpace(sourceValue))
                    {
                        if (mapping.Required)
                            throw new InvalidOperationException(
                                $"La donnée source obligatoire « {mapping.SourceFieldKey} » est absente pour l’occurrence {occurrence.SourceOccurrenceId}.");
                        continue;
                    }

                    values[mapping.FieldDefinitionId] = JsonSerializer.Serialize(sourceValue, JsonOptions);
                }

                if (existingByOccurrence.TryGetValue(occurrenceKey, out var existingLink))
                {
                    var existingRecord = await _recordRepository.GetRecordAsync(existingLink.EntityRecordId, cancellationToken);
                    var recordId = existingRecord is not null && existingRecord.TemplateId == list.RecordTemplateId
                        ? existingLink.EntityRecordId
                        : (await _recordRepository.CreateRecordAsync(list.RecordTemplateId, cancellationToken)).Id;

                    var existingValues = existingRecord is null || existingRecord.TemplateId != list.RecordTemplateId
                        ? new Dictionary<Guid, string>()
                        : existingRecord.Blocks.SelectMany(block => block.Values)
                            .Concat((existingRecord.StandaloneFields ?? [])
                                .Where(field => field.Value is not null)
                                .Select(field => field.Value!))
                            .ToDictionary(value => value.FieldDefinitionId, value => value.ValueJson);
                    var changedValues = values
                        .Where(pair => !existingValues.TryGetValue(pair.Key, out var currentValue) ||
                                       !string.Equals(currentValue, pair.Value, StringComparison.Ordinal))
                        .ToDictionary(pair => pair.Key, pair => pair.Value);
                    var linkStateChanged = !existingLink.IsInCriteria || existingLink.SourceMissing;
                    if (changedValues.Count > 0)
                        await _recordRepository.SaveFieldValuesAsync(recordId, changedValues, cancellationToken);

                    if (changedValues.Count > 0 || linkStateChanged || recordId != existingLink.EntityRecordId)
                    {
                        pendingLinks.Add(existingLink with
                        {
                            EntityRecordId = recordId,
                            IsInCriteria = true,
                            SourceMissing = false,
                            LastSynchronizedAt = DateTime.UtcNow
                        });
                        updated++;
                    }
                }
                else
                {
                    var record = await _recordRepository.CreateRecordAsync(list.RecordTemplateId, cancellationToken);
                    if (values.Count > 0)
                        await _recordRepository.SaveFieldValuesAsync(record.Id, values, cancellationToken);

                    pendingLinks.Add(new ListRecordSourceLink(
                        Guid.Empty,
                        list.WorkspaceId,
                        list.Id,
                        providerKey,
                        occurrence.SourceOccurrenceId,
                        record.Id,
                        true,
                        false,
                        DateTime.UtcNow));
                    created++;
                }
            }

            var markedOutOfCriteria = 0;
            foreach (var oldLink in existingLinks.Where(link =>
                         !currentOccurrenceKeys.Contains(link.DataSourceKey.Trim().ToLowerInvariant() + "|" + link.SourceOccurrenceId) &&
                         link.IsInCriteria))
            {
                pendingLinks.Add(oldLink with
                {
                    IsInCriteria = false,
                    SourceMissing = !allSourceKeys.Contains(oldLink.DataSourceKey.Trim().ToLowerInvariant() + "|" + oldLink.SourceOccurrenceId),
                    LastSynchronizedAt = DateTime.UtcNow
                });
                markedOutOfCriteria++;
            }

            if (pendingLinks.Count > 0)
                await _listRepository.SaveSourceLinksAsync(pendingLinks, cancellationToken);

            return new ListSynchronizationResult(list.Id, created, updated, markedOutOfCriteria, occurrences.Count);
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private static IReadOnlyList<ListFieldSourceMapping> DeserializeMappings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<ListFieldSourceMapping>>(json, JsonOptions) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Le mapping des champs de la liste est invalide.", exception);
        }
    }
}
