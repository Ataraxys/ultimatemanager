using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.Lists.Sources;

namespace UltimateManager.Infrastructure.Persistence.Lists;

/// <summary>
/// Creates the default appointment-history list on demand. The built-in record and
/// display models are defaults, not user-saved reusable list templates.
/// </summary>
public sealed class AgendaListPresetService : IListPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IListRepository _listRepository;
    private readonly IDynamicFormTemplateRepository _templateRepository;
    private readonly IDynamicFormStructureRepository _structureRepository;
    private readonly IWorkspaceContext _workspaceContext;

    public AgendaListPresetService(
        IListRepository listRepository,
        IDynamicFormTemplateRepository templateRepository,
        IDynamicFormStructureRepository structureRepository,
        IWorkspaceContext workspaceContext)
    {
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        _templateRepository = templateRepository ?? throw new ArgumentNullException(nameof(templateRepository));
        _structureRepository = structureRepository ?? throw new ArgumentNullException(nameof(structureRepository));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<ListDefinition> GetOrCreateAgendaHistoryAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var existing = (await _listRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(list => string.Equals(list.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase) &&
                                    string.Equals(list.Name, "Historique agenda", StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
            return existing;

        var recordTemplate = await _templateRepository.CreateAsync("Fiche rendez-vous", "ListItem", cancellationToken);
        var pageId = recordTemplate.Pages?.OrderBy(page => page.DisplayOrder).FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("Le modèle de fiche ne contient aucune page.");

        var client = await AddFieldAsync(recordTemplate.Id, pageId, "Client", FieldType.ShortText, cancellationToken);
        var date = await AddFieldAsync(recordTemplate.Id, pageId, "Date rendez-vous", FieldType.Date, cancellationToken);
        var time = await AddFieldAsync(recordTemplate.Id, pageId, "Heure", FieldType.ShortText, cancellationToken);
        var subject = await AddFieldAsync(recordTemplate.Id, pageId, "Objet", FieldType.ShortText, cancellationToken);
        var status = await AddFieldAsync(recordTemplate.Id, pageId, "Statut", FieldType.ShortText, cancellationToken);
        var location = await AddFieldAsync(recordTemplate.Id, pageId, "Lieu", FieldType.ShortText, cancellationToken);

        // These fields belong to the list item itself and are never overwritten by Agenda sync.
        await AddFieldAsync(recordTemplate.Id, pageId, "Compte rendu", FieldType.LongText, cancellationToken);
        await AddFieldAsync(recordTemplate.Id, pageId, "Commentaires", FieldType.LongText, cancellationToken);
        await AddFieldAsync(recordTemplate.Id, pageId, "Documents", FieldType.Document, cancellationToken);
        await AddFieldAsync(recordTemplate.Id, pageId, "URL", FieldType.Url, cancellationToken);

        var display = new ListDisplayDefinition(
            1,
            [
                new ListDisplayColumn(client.Id, "Client", 0, false),
                new ListDisplayColumn(date.Id, "Date", 1, true),
                new ListDisplayColumn(time.Id, "Heure", 2, true),
                new ListDisplayColumn(subject.Id, "Objet", 3, true),
                new ListDisplayColumn(status.Id, "Statut", 4, true)
            ],
            "agenda.startAt",
            true);

        var mappings = new List<ListFieldSourceMapping>
        {
            new(client.Id, "agenda.client", false),
            new(date.Id, "agenda.date", true),
            new(time.Id, "agenda.startTime", true),
            new(subject.Id, "agenda.title", true),
            new(status.Id, "agenda.status", true),
            new(location.Id, "agenda.location", false)
        };

        var now = DateTime.UtcNow;
        return await _listRepository.SaveAsync(new ListDefinition(
            Guid.NewGuid(),
            _workspaceContext.WorkspaceId,
            "Historique agenda",
            "Historique des rendez-vous liés à la fiche, avec compte rendu, commentaires, documents et URL.",
            "agenda",
            JsonSerializer.Serialize(new AgendaListCriteria(), JsonOptions),
            recordTemplate.Id,
            JsonSerializer.Serialize(display, JsonOptions),
            null,
            true,
            now,
            now,
            JsonSerializer.Serialize(mappings, JsonOptions)), cancellationToken);
    }

    private Task<DynamicFormStructureField> AddFieldAsync(
        Guid templateId,
        Guid pageId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken) =>
        _structureRepository.AddStandaloneFieldAsync(templateId, pageId, label, fieldType, cancellationToken);
}
