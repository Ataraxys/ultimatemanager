using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Lists.Rows;

namespace UltimateManager.Infrastructure.Persistence.Lists;

/// <summary>
/// SQLite adapter for generic list definitions and their optional reusable templates.
/// All queries are scoped to the active workspace. Generated dynamic-form records are
/// intentionally not deleted when a list is deleted, preserving user-entered enrichments.
/// </summary>
public sealed class SqliteListRepository : IListRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;

    public SqliteListRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
    }

    public async Task<IReadOnlyList<ListDefinition>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<ListDefinitionRow>()
            .Where(row => row.WorkspaceId == workspaceId)
            .OrderBy(row => row.Name)
            .ToListAsync(), cancellationToken);
        return rows.Select(Map).ToArray();
    }

    public async Task<ListDefinition?> GetByIdAsync(Guid listId, CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var row = await _database.ReadAsync(connection => connection.FindAsync<ListDefinitionRow>(listId), cancellationToken);
        return row is null || row.WorkspaceId != workspaceId ? null : Map(row);
    }

    public async Task<ListDefinition> SaveAsync(
        ListDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        ValidateDocuments(definition.CriteriaJson, definition.DisplayDefinitionJson, definition.FieldMappingsJson);
        await EnsureRecordTemplateAsync(definition.RecordTemplateId, workspaceId, cancellationToken);

        if (definition.SavedTemplateId is Guid savedTemplateId)
        {
            var template = await GetTemplateAsync(savedTemplateId, cancellationToken);
            if (template is null)
                throw new InvalidOperationException("Le modèle de liste sélectionné n’existe pas dans cet espace de travail.");
            if (template.RecordTemplateId != definition.RecordTemplateId)
                throw new InvalidOperationException("Le modèle de fiche ne correspond pas au modèle de liste sélectionné.");
        }

        var existingRow = definition.Id == Guid.Empty ? null :
            await _database.ReadAsync(connection => connection.FindAsync<ListDefinitionRow>(definition.Id), cancellationToken);
        if (existingRow is not null && existingRow.WorkspaceId != workspaceId)
            throw new InvalidOperationException("La liste n’appartient pas à l’espace de travail actif.");
        var existing = existingRow is null ? null : Map(existingRow);

        var now = DateTime.UtcNow;
        var row = new ListDefinitionRow
        {
            Id = existing?.Id ?? (definition.Id == Guid.Empty ? Guid.NewGuid() : definition.Id),
            WorkspaceId = workspaceId,
            Name = RequiredName(definition.Name),
            Description = definition.Description ?? string.Empty,
            DataSourceKey = NormalizeKey(definition.DataSourceKey),
            CriteriaJson = definition.CriteriaJson,
            RecordTemplateId = definition.RecordTemplateId,
            DisplayDefinitionJson = definition.DisplayDefinitionJson,
            FieldMappingsJson = definition.FieldMappingsJson,
            SavedTemplateId = definition.SavedTemplateId,
            IsEnabled = definition.IsEnabled,
            CreatedAt = existing?.CreatedAt ?? (definition.CreatedAt == default ? now : definition.CreatedAt),
            UpdatedAt = now
        };

        await _database.ExecuteWriteAsync(connection => connection.InsertOrReplaceAsync(row), cancellationToken);
        return Map(row);
    }

    public async Task<ListDefinition> SaveAsync(
        ListDefinition definition,
        bool saveAsTemplate,
        string? templateName = null,
        CancellationToken cancellationToken = default,
        bool createNewTemplate = false)
    {
        var saved = await SaveAsync(definition, cancellationToken);
        if (!saveAsTemplate)
            return saved;

        var template = await SaveTemplateAsync(new ListTemplate(
            createNewTemplate ? Guid.NewGuid() : saved.SavedTemplateId ?? Guid.Empty,
            saved.WorkspaceId,
            string.IsNullOrWhiteSpace(templateName) ? saved.Name : templateName.Trim(),
            saved.Description,
            saved.DataSourceKey,
            NormalizeTemplateCriteria(saved.DataSourceKey, saved.CriteriaJson),
            saved.RecordTemplateId,
            saved.DisplayDefinitionJson,
            DateTime.UtcNow,
            DateTime.UtcNow,
            saved.FieldMappingsJson), cancellationToken);

        return await SaveAsync(saved with { SavedTemplateId = template.Id }, cancellationToken);
    }

    public async Task DeleteAsync(Guid listId, CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        await _database.ExecuteWriteAsync(async connection =>
        {
            var row = await connection.FindAsync<ListDefinitionRow>(listId);
            if (row is null || row.WorkspaceId != workspaceId)
                return;
            await connection.Table<ListRecordSourceLinkRow>()
                .Where(link => link.WorkspaceId == workspaceId && link.ListDefinitionId == listId)
                .DeleteAsync();
            await connection.DeleteAsync(row);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<ListTemplate>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.Table<ListTemplateRow>()
            .Where(row => row.WorkspaceId == workspaceId)
            .OrderBy(row => row.Name)
            .ToListAsync(), cancellationToken);
        return rows.Select(Map).ToArray();
    }

    public async Task<ListTemplate?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var row = await _database.ReadAsync(connection => connection.FindAsync<ListTemplateRow>(templateId), cancellationToken);
        return row is null || row.WorkspaceId != workspaceId ? null : Map(row);
    }

    public async Task<ListTemplate> SaveTemplateAsync(
        ListTemplate template,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        ValidateDocuments(template.CriteriaJson, template.DisplayDefinitionJson, template.FieldMappingsJson);
        await EnsureRecordTemplateAsync(template.RecordTemplateId, workspaceId, cancellationToken);

        var templateName = RequiredName(template.Name);
        ListTemplateRow? existingRow;
        if (template.Id == Guid.Empty)
        {
            var sameName = (await GetTemplatesAsync(cancellationToken))
                .FirstOrDefault(item => string.Equals(item.Name, templateName, StringComparison.OrdinalIgnoreCase));
            existingRow = sameName is null
                ? null
                : await _database.ReadAsync(connection => connection.FindAsync<ListTemplateRow>(sameName.Id), cancellationToken);
        }
        else
        {
            existingRow = await _database.ReadAsync(
                connection => connection.FindAsync<ListTemplateRow>(template.Id), cancellationToken);
        }
        if (existingRow is not null && existingRow.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le modèle n’appartient pas à l’espace de travail actif.");
        if (existingRow is not null && existingRow.RecordTemplateId != template.RecordTemplateId)
            throw new InvalidOperationException("Pour changer de modèle de fiche, créez un nouveau modèle de liste.");
        var existing = existingRow is null ? null : Map(existingRow);
        var now = DateTime.UtcNow;
        var row = new ListTemplateRow
        {
            Id = existing?.Id ?? (template.Id == Guid.Empty ? Guid.NewGuid() : template.Id),
            WorkspaceId = workspaceId,
            Name = templateName,
            Description = template.Description ?? string.Empty,
            DataSourceKey = NormalizeKey(template.DataSourceKey),
            CriteriaJson = template.CriteriaJson,
            RecordTemplateId = template.RecordTemplateId,
            DisplayDefinitionJson = template.DisplayDefinitionJson,
            FieldMappingsJson = template.FieldMappingsJson,
            CreatedAt = existing?.CreatedAt ?? (template.CreatedAt == default ? now : template.CreatedAt),
            UpdatedAt = now
        };

        await _database.ExecuteWriteAsync(connection => connection.InsertOrReplaceAsync(row), cancellationToken);
        return Map(row);
    }

    public async Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        await _database.ExecuteWriteAsync(async connection =>
        {
            var row = await connection.FindAsync<ListTemplateRow>(templateId);
            if (row is null || row.WorkspaceId != workspaceId)
                return;

            var inUse = await connection.Table<ListDefinitionRow>()
                .Where(list => list.WorkspaceId == workspaceId && list.SavedTemplateId == templateId)
                .CountAsync();
            if (inUse > 0)
                throw new InvalidOperationException("Ce modèle est encore utilisé par une ou plusieurs listes.");

            await connection.DeleteAsync(row);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<ListRecordSourceLink>> GetSourceLinksAsync(
        Guid listId,
        CancellationToken cancellationToken = default)
    {
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var list = await GetByIdAsync(listId, cancellationToken);
        if (list is null)
            return [];

        var rows = await _database.ReadAsync(connection => connection.Table<ListRecordSourceLinkRow>()
            .Where(row => row.WorkspaceId == workspaceId && row.ListDefinitionId == listId)
            .ToListAsync(), cancellationToken);
        return rows.Select(Map).ToArray();
    }

    public async Task<ListRecordSourceLink> SaveSourceLinkAsync(
        ListRecordSourceLink link,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var list = await GetByIdAsync(link.ListDefinitionId, cancellationToken)
            ?? throw new InvalidOperationException("La liste source n’existe pas dans cet espace de travail.");
        var sourceKey = NormalizeKey(link.DataSourceKey);
        if (string.IsNullOrWhiteSpace(sourceKey) || string.IsNullOrWhiteSpace(link.SourceOccurrenceId))
            throw new ArgumentException("La source et l’identifiant stable de l’occurrence sont obligatoires.");
        if (!string.Equals(list.DataSourceKey, sourceKey, StringComparison.Ordinal))
            throw new InvalidOperationException("La source de l’occurrence ne correspond pas à celle de la liste.");
        if (link.EntityRecordId == Guid.Empty)
            throw new ArgumentException("La fiche dynamique associée est obligatoire.");
        var record = await _database.ReadAsync(
            connection => connection.FindAsync<EntityRecordRow>(link.EntityRecordId),
            cancellationToken);
        if (record is null || record.WorkspaceId != workspaceId || record.TemplateId != list.RecordTemplateId)
            throw new InvalidOperationException("La fiche associée n’appartient pas à la liste ou à l’espace de travail actif.");

        var requestedIdRow = link.Id == Guid.Empty ? null :
            await _database.ReadAsync(connection => connection.FindAsync<ListRecordSourceLinkRow>(link.Id), cancellationToken);
        if (requestedIdRow is not null &&
            (requestedIdRow.WorkspaceId != workspaceId ||
             requestedIdRow.ListDefinitionId != link.ListDefinitionId ||
             !string.Equals(requestedIdRow.DataSourceKey, sourceKey, StringComparison.Ordinal) ||
             !string.Equals(requestedIdRow.SourceOccurrenceId, link.SourceOccurrenceId, StringComparison.Ordinal)))
            throw new InvalidOperationException("L’identifiant de liaison est déjà utilisé par une autre occurrence ou liste.");

        var row = await _database.ReadAsync(connection => connection.Table<ListRecordSourceLinkRow>()
            .Where(item => item.WorkspaceId == workspaceId &&
                           item.ListDefinitionId == link.ListDefinitionId &&
                           item.DataSourceKey == sourceKey &&
                           item.SourceOccurrenceId == link.SourceOccurrenceId)
            .FirstOrDefaultAsync(), cancellationToken);

        var saved = new ListRecordSourceLinkRow
        {
            Id = row?.Id ?? (link.Id == Guid.Empty ? Guid.NewGuid() : link.Id),
            WorkspaceId = workspaceId,
            ListDefinitionId = link.ListDefinitionId,
            DataSourceKey = sourceKey,
            SourceOccurrenceId = link.SourceOccurrenceId,
            EntityRecordId = link.EntityRecordId,
            IsInCriteria = link.IsInCriteria,
            SourceMissing = link.SourceMissing,
            LastSynchronizedAt = link.LastSynchronizedAt == default ? DateTime.UtcNow : link.LastSynchronizedAt
        };
        await _database.ExecuteWriteAsync(connection => connection.InsertOrReplaceAsync(saved), cancellationToken);
        return Map(saved);
    }

    public async Task<IReadOnlyList<ListRecordSourceLink>> SaveSourceLinksAsync(
        IReadOnlyCollection<ListRecordSourceLink> links,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(links);
        if (links.Count == 0)
            return [];

        var workspaceId = await GetWorkspaceIdAsync(cancellationToken);
        var listIds = links.Select(link => link.ListDefinitionId).Distinct().ToArray();
        if (listIds.Length != 1)
            throw new ArgumentException("Un lot de liaisons doit concerner une seule liste.", nameof(links));

        var list = await GetByIdAsync(listIds[0], cancellationToken)
            ?? throw new InvalidOperationException("La liste source n’existe pas dans cet espace de travail.");
        var normalized = links.Select(link =>
        {
            var sourceKey = NormalizeKey(link.DataSourceKey);
            if (string.IsNullOrWhiteSpace(sourceKey) || string.IsNullOrWhiteSpace(link.SourceOccurrenceId))
                throw new ArgumentException("La source et l’identifiant stable de l’occurrence sont obligatoires.", nameof(links));
            if (!string.Equals(list.DataSourceKey, sourceKey, StringComparison.Ordinal))
                throw new InvalidOperationException("La source de l’occurrence ne correspond pas à celle de la liste.");
            if (link.EntityRecordId == Guid.Empty)
                throw new ArgumentException("La fiche dynamique associée est obligatoire.", nameof(links));
            return link with { DataSourceKey = sourceKey };
        }).ToArray();

        var duplicateKeys = normalized
            .GroupBy(link => link.DataSourceKey + "|" + link.SourceOccurrenceId, StringComparer.Ordinal)
            .Any(group => group.Count() > 1);
        if (duplicateKeys)
            throw new ArgumentException("Le lot contient plusieurs liaisons pour la même occurrence source.", nameof(links));

        var savedRows = new List<ListRecordSourceLinkRow>(normalized.Length);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var requestedRecordIds = normalized.Select(link => link.EntityRecordId).ToHashSet();
            var records = new HashSet<Guid>();
            foreach (var recordIdBatch in requestedRecordIds.Chunk(500))
            {
                var batchIds = recordIdBatch.ToArray();
                var batchRecords = connection.Table<EntityRecordRow>()
                    .Where(record => record.WorkspaceId == workspaceId &&
                                     record.TemplateId == list.RecordTemplateId &&
                                     batchIds.Contains(record.Id))
                    .ToList();
                records.UnionWith(batchRecords.Select(record => record.Id));
            }
            if (normalized.Any(link => !records.Contains(link.EntityRecordId)))
                throw new InvalidOperationException("Une fiche associée n’appartient pas à la liste ou à l’espace de travail actif.");

            var existing = connection.Table<ListRecordSourceLinkRow>()
                .Where(row => row.WorkspaceId == workspaceId && row.ListDefinitionId == list.Id)
                .ToList()
                .ToDictionary(row => row.DataSourceKey + "|" + row.SourceOccurrenceId, StringComparer.Ordinal);

            foreach (var link in normalized)
            {
                if (link.Id != Guid.Empty)
                {
                    var requested = connection.Find<ListRecordSourceLinkRow>(link.Id);
                    if (requested is not null &&
                        (requested.WorkspaceId != workspaceId ||
                         requested.ListDefinitionId != list.Id ||
                         !string.Equals(requested.DataSourceKey, link.DataSourceKey, StringComparison.Ordinal) ||
                         !string.Equals(requested.SourceOccurrenceId, link.SourceOccurrenceId, StringComparison.Ordinal)))
                        throw new InvalidOperationException("L’identifiant de liaison est déjà utilisé par une autre occurrence ou liste.");
                }

                var key = link.DataSourceKey + "|" + link.SourceOccurrenceId;
                existing.TryGetValue(key, out var current);
                var row = new ListRecordSourceLinkRow
                {
                    Id = current?.Id ?? (link.Id == Guid.Empty ? Guid.NewGuid() : link.Id),
                    WorkspaceId = workspaceId,
                    ListDefinitionId = list.Id,
                    DataSourceKey = link.DataSourceKey,
                    SourceOccurrenceId = link.SourceOccurrenceId,
                    EntityRecordId = link.EntityRecordId,
                    IsInCriteria = link.IsInCriteria,
                    SourceMissing = link.SourceMissing,
                    LastSynchronizedAt = link.LastSynchronizedAt == default ? DateTime.UtcNow : link.LastSynchronizedAt
                };
                connection.InsertOrReplace(row);
                savedRows.Add(row);
            }
        }, cancellationToken);

        return savedRows.Select(Map).ToArray();
    }

    private async Task<Guid> GetWorkspaceIdAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        if (_workspaceContext.WorkspaceId == Guid.Empty)
            throw new InvalidOperationException("Aucun espace de travail actif.");
        return _workspaceContext.WorkspaceId;
    }

    private async Task EnsureRecordTemplateAsync(
        Guid templateId,
        Guid workspaceId,
        CancellationToken cancellationToken)
    {
        if (templateId == Guid.Empty)
            throw new ArgumentException("Le modèle de fiche est obligatoire.", nameof(templateId));
        var template = await _templateCatalog.GetByIdAsync(templateId, cancellationToken);
        if (template is null || template.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le modèle de fiche n’existe pas dans cet espace de travail.");
        if (!string.Equals(template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Le modèle de fiche doit être de type ListItem.");
    }

    private static void ValidateDocuments(string criteriaJson, string displayJson, string fieldMappingsJson)
    {
        try
        {
            using var criteria = JsonDocument.Parse(string.IsNullOrWhiteSpace(criteriaJson) ? "{}" : criteriaJson);
            using var display = JsonDocument.Parse(string.IsNullOrWhiteSpace(displayJson) ? "{\"Version\":1,\"Columns\":[]}" : displayJson);
            using var mappings = JsonDocument.Parse(string.IsNullOrWhiteSpace(fieldMappingsJson) ? "[]" : fieldMappingsJson);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Les critères ou la définition d’affichage de la liste contiennent un JSON invalide.", exception);
        }
    }

    private static string RequiredName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("Le nom est obligatoire.", nameof(name)) : name.Trim();

    private static string NormalizeTemplateCriteria(string? dataSourceKey, string criteriaJson)
    {
        if (!string.Equals(dataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase))
            return criteriaJson;

        try
        {
            var criteria = System.Text.Json.JsonSerializer.Deserialize<AgendaListCriteria>(
                criteriaJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                ?? new AgendaListCriteria();
            return System.Text.Json.JsonSerializer.Serialize(criteria with { ContactId = null });
        }
        catch (System.Text.Json.JsonException)
        {
            throw new InvalidOperationException("Les critères Agenda ne peuvent pas être enregistrés comme modèle réutilisable.");
        }
    }

    private static string? NormalizeKey(string? key) => string.IsNullOrWhiteSpace(key) ? null : key.Trim().ToLowerInvariant();

    private static ListDefinition Map(ListDefinitionRow row) => new(
        row.Id, row.WorkspaceId, row.Name, row.Description, row.DataSourceKey, row.CriteriaJson,
        row.RecordTemplateId, row.DisplayDefinitionJson, row.SavedTemplateId, row.IsEnabled,
        row.CreatedAt, row.UpdatedAt, row.FieldMappingsJson);

    private static ListTemplate Map(ListTemplateRow row) => new(
        row.Id, row.WorkspaceId, row.Name, row.Description, row.DataSourceKey, row.CriteriaJson,
        row.RecordTemplateId, row.DisplayDefinitionJson, row.CreatedAt, row.UpdatedAt, row.FieldMappingsJson);

    private static ListRecordSourceLink Map(ListRecordSourceLinkRow row) => new(
        row.Id, row.WorkspaceId, row.ListDefinitionId, row.DataSourceKey, row.SourceOccurrenceId,
        row.EntityRecordId, row.IsInCriteria, row.SourceMissing, row.LastSynchronizedAt);
}
