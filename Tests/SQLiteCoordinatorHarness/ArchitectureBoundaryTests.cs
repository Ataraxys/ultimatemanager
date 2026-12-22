using System.Xml.Linq;
using System.Text.RegularExpressions;
using UltimateManager.Services;

internal static class ArchitectureBoundaryTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using SQLite;",
        "using SQLiteNetExtensions",
        "using Microsoft.Maui",
        "using UltimateManager.Models",
        "using UltimateManager.Services",
        "using UltimateManager.Infrastructure",
        "UltimateManager.Infrastructure.",
        "SQLiteConnection",
        "SQLiteAsyncConnection",
        "[Table("
    ];

    public static Task DomainAndApplicationStayFrameworkIndependentAsync()
    {
        var root = FindRepositoryRoot();
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Domain", "UltimateManager.Domain.csproj"),
            "Domain",
            []);
        AssertProjectHasNoForbiddenPackages(
            Path.Combine(root, "src", "UltimateManager.Application", "UltimateManager.Application.csproj"),
            "Application",
            ["UltimateManager.Domain.csproj"]);
        AssertInfrastructureProjectBoundary(root);
        AssertMauiCompositionBoundary(root);
        AssertShellRoutesAreRegisteredInDependencyInjection(root);
        AssertStaticServiceLocatorIsAbsent(root);
        AssertPageLayoutOperations();
        AssertDuplicatedPageLayoutOperations();
        AssertClientLocationInputOperations();
        AssertClientTagInputOperations();
        AssertClientEditStarterTemplateOperations();
        AssertDynamicRecordStructureSnapshotCaptureOperations();
        AssertDynamicFieldOptionsCopyOperations();

        var viewModelFiles = EnumerateSourceFiles(Path.Combine(root, "ViewModels"));
        var viewModelViolations = FindSourceViolations(root, viewModelFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure.", "using SQLite;", "SQLiteConnection", "SQLiteAsyncConnection"]);

        var serviceFiles = EnumerateSourceFiles(Path.Combine(root, "Services"));
        var serviceViolations = FindSourceViolations(root, serviceFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure."]);

        // Views are presentation code too: they may call Application contracts,
        // but must never depend on Infrastructure or SQLite implementation details.
        var viewFiles = EnumerateSourceFiles(Path.Combine(root, "Views"));
        var viewViolations = FindSourceViolations(root, viewFiles,
            ["using UltimateManager.Infrastructure", "UltimateManager.Infrastructure.", "using SQLite;", "SQLiteConnection", "SQLiteAsyncConnection"]);

        var domainFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Domain"));
        var applicationFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Application"));
        var violations = FindSourceViolations(root, domainFiles.Concat(applicationFiles), ForbiddenSourceTokens);
        var infrastructureFiles = EnumerateSourceFiles(Path.Combine(root, "src", "UltimateManager.Infrastructure"));
        var infrastructureViolations = FindSourceViolations(
            root,
            infrastructureFiles,
            ["using Microsoft.Maui", "using UltimateManager.Models", "using UltimateManager.Services"]);

        if (violations.Length > 0 || infrastructureViolations.Length > 0 || viewModelViolations.Length > 0 || serviceViolations.Length > 0 || viewViolations.Length > 0)
        {
            throw new InvalidOperationException(
                "Architecture layers contain forbidden outward dependencies:" +
                Environment.NewLine + string.Join(Environment.NewLine, violations.Concat(infrastructureViolations).Concat(viewModelViolations).Concat(serviceViolations).Concat(viewViolations)));
        }

        return Task.CompletedTask;
    }



    private static void AssertDuplicatedPageLayoutOperations()
    {
        var sourcePageId = Guid.NewGuid();
        var sourceBlockId = Guid.NewGuid();
        var sourceFieldId = Guid.NewGuid();
        var copiedBlockId = Guid.NewGuid();
        var copiedFieldId = Guid.NewGuid();
        var source = new DynamicFormTemplatePage(
            sourcePageId, "Contacts", 2,
            [
                new("Block", sourceBlockId, null, 0),
                new("Field", null, sourceFieldId, 1)
            ]);

        var copyId = Guid.NewGuid();
        var copy = DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            source, copyId,
            [
                new("Field", null, copiedFieldId, 1),
                new("Block", copiedBlockId, null, 0)
            ], displayOrder: 3);

        if (copy.Id != copyId || copy.Id == source.Id ||
            copy.Title != "Contacts (copie)" || copy.DisplayOrder != 3 ||
            copy.Items.Count != 2 ||
            copy.Items[0].BlockId != copiedBlockId || copy.Items[0].DisplayOrder != 0 ||
            copy.Items[1].FieldId != copiedFieldId || copy.Items[1].DisplayOrder != 1 ||
            copy.Items.Any(item => item.BlockId == sourceBlockId || item.FieldId == sourceFieldId))
            throw new InvalidOperationException("La duplication de page doit conserver l'ordre tout en ne référençant que les définitions copiées.");

        try
        {
            DynamicFormPageLayoutOperations.CreateDuplicatedPage(source, sourcePageId, [], displayOrder: 3);
            throw new InvalidOperationException("La duplication doit refuser de réutiliser l'identifiant de la page source.");
        }
        catch (ArgumentException) { }

        try
        {
            DynamicFormPageLayoutOperations.CreateDuplicatedPage(source, Guid.NewGuid(),
                [new("Block", copiedBlockId, null, 0), new("Block", copiedBlockId, null, 1)], displayOrder: 3);
            throw new InvalidOperationException("La duplication doit refuser les références de définition répétées.");
        }
        catch (ArgumentException) { }
    }

    private static void AssertClientEditStarterTemplateOperations()
    {
        var ids = new Queue<Guid>(Enumerable.Range(1, 4)
            .Select(value => Guid.Parse($"00000000-0000-0000-0000-{value:000000000000}")));
        var template = ClientEditTemplateOperations.CreateStarterTemplate(() => ids.Dequeue());

        if (ids.Count != 0 ||
            template.Template.Id != Guid.Empty ||
            template.Template.Name != "Fiche de départ" ||
            template.Template.EntityType != "Client" ||
            template.Blocks.Count != 2)
            throw new InvalidOperationException("Le modèle de départ doit conserver son identité et ses deux blocs attendus.");

        var address = template.Blocks[0];
        var meetings = template.Blocks[1];
        if (address.Block.Name != "Adresse" || address.Block.DisplayOrder != 0 ||
            address.Fields.Count != 1 || address.Fields[0].Label != "Adresse" ||
            address.Fields[0].BlockDefinitionId != address.Block.Id ||
            address.Fields[0].FieldType != FieldType.Address || address.Fields[0].DisplayOrder != 0)
            throw new InvalidOperationException("Le bloc Adresse du modèle de départ doit contenir un champ Adresse correctement lié.");

        if (meetings.Block.Name != "Rendez-vous" || meetings.Block.DisplayOrder != 1 ||
            meetings.Fields.Count != 1 || meetings.Fields[0].Label != "Agenda" ||
            meetings.Fields[0].BlockDefinitionId != meetings.Block.Id ||
            meetings.Fields[0].FieldType != FieldType.Meetings || meetings.Fields[0].DisplayOrder != 0)
            throw new InvalidOperationException("Le bloc Rendez-vous du modèle de départ doit contenir un champ Agenda correctement lié.");

        var allIds = new[]
        {
            address.Block.Id, address.Fields[0].Id,
            meetings.Block.Id, meetings.Fields[0].Id
        };
        if (allIds.Distinct().Count() != allIds.Length)
            throw new InvalidOperationException("Chaque bloc et champ du modèle de départ doit recevoir un identifiant distinct.");
    }

    private static void AssertClientTagInputOperations()
    {
        static string[] Parse(string? value) => ClientTagInputOperations.ParseTags(value).ToArray();

        if (Parse(null).Length != 0 || Parse("  ").Length != 0)
            throw new InvalidOperationException("Les tags absents ou vides doivent produire une collection vide.");

        var json = Parse("  [\"VIP\", \" urgent \", \"vip\", null, \"\"]");
        if (!json.SequenceEqual(["VIP", "urgent"]))
            throw new InvalidOperationException("Le JSON doit être normalisé, dédoublonné sans distinction de casse et conserver le premier ordre.");

        var legacy = Parse("VIP, urgent;VIP\nClient fidèle");
        if (!legacy.SequenceEqual(["VIP", "urgent", "Client fidèle"]))
            throw new InvalidOperationException("Le format historique séparé par virgules, points-virgules et retours ligne doit rester compatible.");

        var malformedJson = Parse("[VIP, urgent]");
        if (!malformedJson.SequenceEqual(["[VIP", "urgent]"]))
            throw new InvalidOperationException("Un ancien texte ressemblant à du JSON invalide doit conserver le fallback délimité.");

        var scalarJson = Parse("[\"VIP\"]");
        if (!scalarJson.SequenceEqual(["VIP"]))
            throw new InvalidOperationException("Un tableau JSON valide doit être lu sans altérer les tags.");
    }

    private static void AssertClientLocationInputOperations()
    {
        if (ClientLocationInputOperations.NormalizeAddress(null) != string.Empty ||
            ClientLocationInputOperations.NormalizeAddress("  ") != string.Empty ||
            ClientLocationInputOperations.NormalizeAddress("  Rue A  \r\n  1000 Bruxelles  \nBelgique ") != "Rue A, 1000 Bruxelles, Belgique")
            throw new InvalidOperationException("La normalisation d'adresse doit supprimer les lignes vides et espaces sans perdre les segments.");

        if (!ClientLocationInputOperations.TryParseCoordinate("50.8466", out var latitude) || latitude != 50.8466d ||
            !ClientLocationInputOperations.TryParseCoordinate("", out var emptyCoordinate) || emptyCoordinate is not null ||
            !ClientLocationInputOperations.TryParseCoordinate("   ", out var whitespaceCoordinate) || whitespaceCoordinate is not null)
            throw new InvalidOperationException("Les coordonnées doivent être analysées en invariant et les valeurs vides rester nulles.");

        if (ClientLocationInputOperations.TryParseCoordinate("50,8466", out var invalidCoordinate) || invalidCoordinate is not null ||
            ClientLocationInputOperations.TryParseCoordinate("north", out invalidCoordinate) || invalidCoordinate is not null)
            throw new InvalidOperationException("Une coordonnée invalide ne doit pas être acceptée ni partiellement convertie.");

        if (!ClientLocationInputOperations.TryParseLatitude("-90", out var minimumLatitude) || minimumLatitude != -90d ||
            !ClientLocationInputOperations.TryParseLatitude("90", out var maximumLatitude) || maximumLatitude != 90d ||
            !ClientLocationInputOperations.TryParseLongitude("-180", out var minimumLongitude) || minimumLongitude != -180d ||
            !ClientLocationInputOperations.TryParseLongitude("180", out var maximumLongitude) || maximumLongitude != 180d)
            throw new InvalidOperationException("Les limites géographiques valides doivent être acceptées.");

        foreach (var invalidLatitude in new[] { "-90.0001", "90.0001", "NaN", "Infinity", "-Infinity" })
        {
            if (ClientLocationInputOperations.TryParseLatitude(invalidLatitude, out var parsed) || parsed is not null)
                throw new InvalidOperationException("Une latitude non finie ou hors plage doit être rejetée.");
        }

        foreach (var invalidLongitude in new[] { "-180.0001", "180.0001", "NaN", "Infinity", "-Infinity" })
        {
            if (ClientLocationInputOperations.TryParseLongitude(invalidLongitude, out var parsed) || parsed is not null)
                throw new InvalidOperationException("Une longitude non finie ou hors plage doit être rejetée.");
        }

        if (!ClientLocationInputOperations.TryParseCoordinatePair("50.8466", "4.3517", out var pairedLatitude, out var pairedLongitude) ||
            pairedLatitude != 50.8466d || pairedLongitude != 4.3517d ||
            !ClientLocationInputOperations.TryParseCoordinatePair("", "", out pairedLatitude, out pairedLongitude) ||
            pairedLatitude is not null || pairedLongitude is not null)
            throw new InvalidOperationException("Une paire GPS valide ou entièrement absente doit être acceptée.");

        if (ClientLocationInputOperations.TryParseCoordinatePair("50.8466", "", out pairedLatitude, out pairedLongitude) ||
            pairedLatitude is not null || pairedLongitude is not null ||
            ClientLocationInputOperations.TryParseCoordinatePair("91", "4.3517", out pairedLatitude, out pairedLongitude))
            throw new InvalidOperationException("Une paire GPS incomplète ou hors plage doit être rejetée.");
    }

    private static void AssertPageLayoutOperations()
    {
        var firstBlock = Guid.NewGuid();
        var secondBlock = Guid.NewGuid();
        var standaloneField = Guid.NewGuid();
        var firstPageId = Guid.NewGuid();
        var secondPageId = Guid.NewGuid();
        IReadOnlyList<DynamicFormTemplatePage> pages =
        [
            new(firstPageId, "Général", 0,
            [
                new("Block", firstBlock, null, 0),
                new("Field", null, standaloneField, 1),
                new("Block", secondBlock, null, 2)
            ]),
            new(secondPageId, "Autres", 1, [])
        ];

        var reordered = DynamicFormPageLayoutOperations.MoveItemWithinPage(
            pages, firstPageId, "Block", secondBlock, "Block", firstBlock, placeAfter: false)
            ?? throw new InvalidOperationException("Le déplacement intra-page valide doit produire une disposition.");
        var reorderedItems = reordered[0].Items.OrderBy(item => item.DisplayOrder).ToArray();
        if (reorderedItems[0].BlockId != secondBlock ||
            reorderedItems[1].BlockId != firstBlock ||
            reorderedItems[2].FieldId != standaloneField ||
            !reorderedItems.Select(item => item.DisplayOrder).SequenceEqual([0, 1, 2]))
            throw new InvalidOperationException("Le déplacement intra-page doit préserver les éléments et normaliser leur ordre.");

        var moved = DynamicFormPageLayoutOperations.MoveItemToPage(
            reordered, "Field", standaloneField, secondPageId)
            ?? throw new InvalidOperationException("Le déplacement inter-page valide doit produire une disposition.");
        if (moved[0].Items.Any(item => item.FieldId == standaloneField) ||
            moved[1].Items.SingleOrDefault()?.FieldId != standaloneField ||
            moved[1].Items[0].DisplayOrder != 0)
            throw new InvalidOperationException("Le déplacement inter-page doit transférer exactement l'élément et normaliser les ordres.");

        var movedPage = DynamicFormPageLayoutOperations.MovePage(moved, secondPageId, firstPageId)
            ?? throw new InvalidOperationException("Le déplacement de page valide doit produire une disposition.");
        if (movedPage[0].Id != secondPageId || movedPage[1].Id != firstPageId ||
            !movedPage.Select(page => page.DisplayOrder).SequenceEqual([0, 1]))
            throw new InvalidOperationException("Le déplacement de page doit préserver les identités et normaliser l'ordre.");

        if (DynamicFormPageLayoutOperations.MovePage(movedPage, firstPageId, firstPageId) is not null ||
            DynamicFormPageLayoutOperations.MoveItemToPage(movedPage, "Unknown", firstBlock, secondPageId) is not null ||
            DynamicFormPageLayoutOperations.MoveItemWithinPage(movedPage, firstPageId, "Block", firstBlock, "Block", firstBlock) is not null)
            throw new InvalidOperationException("Les déplacements invalides ou sans effet doivent être ignorés.");

        var movedToEnd = DynamicFormPageLayoutOperations.MoveItemToEnd(pages, "Block", firstBlock)
            ?? throw new InvalidOperationException("Un élément non final doit pouvoir être déplacé à la fin de sa page.");
        var movedToEndItems = movedToEnd[0].Items.OrderBy(item => item.DisplayOrder).ToArray();
        if (movedToEndItems[^1].BlockId != firstBlock ||
            !movedToEndItems.Select(item => item.DisplayOrder).SequenceEqual([0, 1, 2]) ||
            movedToEnd[1].Items.Count != pages[1].Items.Count)
            throw new InvalidOperationException("Le déplacement en fin de page doit normaliser l'ordre sans modifier les autres pages.");

        if (DynamicFormPageLayoutOperations.MoveItemToEnd(pages, "Block", secondBlock) is not null ||
            DynamicFormPageLayoutOperations.MoveItemToEnd(pages, "Field", Guid.NewGuid()) is not null ||
            DynamicFormPageLayoutOperations.MoveItemToEnd(pages, "Unknown", firstBlock) is not null)
            throw new InvalidOperationException("Un élément déjà final, absent ou de type invalide ne doit pas modifier la disposition.");

        var movedStandalone = DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(pages, standaloneField, 1)
            ?? throw new InvalidOperationException("Un champ autonome doit pouvoir avancer d'une position.");
        var movedStandaloneItems = movedStandalone[0].Items.OrderBy(item => item.DisplayOrder).ToArray();
        if (movedStandaloneItems[0].BlockId != firstBlock ||
            movedStandaloneItems[1].BlockId != secondBlock ||
            movedStandaloneItems[2].FieldId != standaloneField ||
            !movedStandaloneItems.Select(item => item.DisplayOrder).SequenceEqual([0, 1, 2]) ||
            movedStandalone[1].Id != secondPageId)
            throw new InvalidOperationException("Le déplacement d'un champ autonome doit conserver les blocs, les autres pages et normaliser l'ordre.");

        var clampedStandalone = DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(pages, standaloneField, 99)
            ?? throw new InvalidOperationException("Un décalage positif important doit atteindre la dernière position.");
        if (clampedStandalone[0].Items.OrderBy(item => item.DisplayOrder).Last().FieldId != standaloneField ||
            DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(clampedStandalone, standaloneField, 99) is not null ||
            DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(pages, Guid.NewGuid(), 1) is not null ||
            DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(pages, standaloneField, 0) is not null)
            throw new InvalidOperationException("Les bornes, identifiants absents et décalages nuls doivent être gérés sans mutation superflue.");

        var placeAfter = DynamicFormPageLayoutOperations.MoveItemWithinPage(
            pages, firstPageId, "Block", firstBlock, "Block", secondBlock, placeAfter: true)
            ?? throw new InvalidOperationException("Le déplacement avec insertion après la cible doit produire une disposition.");
        var placeAfterItems = placeAfter[0].Items.OrderBy(item => item.DisplayOrder).ToArray();
        if (placeAfterItems[0].FieldId != standaloneField ||
            placeAfterItems[1].BlockId != secondBlock ||
            placeAfterItems[2].BlockId != firstBlock)
            throw new InvalidOperationException("placeAfter doit insérer l'élément immédiatement après la cible, sans perdre les autres éléments.");

        var offsetPage = DynamicFormPageLayoutOperations.MovePageByOffset(
            movedPage, firstPageId, -1)
            ?? throw new InvalidOperationException("Le déplacement de page par décalage valide doit produire une disposition.");
        if (offsetPage[0].Id != firstPageId ||
            !offsetPage.Select(page => page.DisplayOrder).SequenceEqual([0, 1]) ||
            DynamicFormPageLayoutOperations.MovePageByOffset(offsetPage, firstPageId, -1) is not null)
            throw new InvalidOperationException("Le déplacement par décalage doit respecter les bornes et normaliser les ordres.");

        var clampedOffsetPage = DynamicFormPageLayoutOperations.MovePageByOffset(
            movedPage, secondPageId, 99)
            ?? throw new InvalidOperationException("Un décalage positif important doit déplacer la page vers la dernière position.");
        if (clampedOffsetPage[^1].Id != secondPageId ||
            !clampedOffsetPage.Select(page => page.DisplayOrder).SequenceEqual([0, 1]))
            throw new InvalidOperationException("Un décalage hors limite doit être borné à la dernière page et renormaliser les index.");

        if (DynamicFormPageLayoutOperations.MoveItemToPage(
                movedPage, "Block", Guid.Empty, secondPageId) is not null ||
            DynamicFormPageLayoutOperations.MoveItemToPage(
                movedPage, "Block", firstBlock, Guid.NewGuid()) is not null)
            throw new InvalidOperationException("Un déplacement inter-page avec identifiant invalide ou page cible inconnue doit être ignoré.");

        AssertDefinitionsArePlacedExactlyOnce();
        AssertDraftFieldValueTransfer();
        AssertDynamicFieldValueValidation();
        AssertDraftValueCapture();
        AssertStructureSnapshotPageSelection();
        AssertBoundedUndoRedoHistory();
    }

    private static void AssertDraftFieldValueTransfer()
    {
        var textKey = new DraftFieldKey(FieldType.ShortText, "NOM");
        var saved = new Dictionary<DraftFieldKey, string> { [textKey] = "old" };
        DraftFieldValueTransferOperations.MergeUniqueValues(saved,
        [
            new(FieldType.ShortText, " Nom ", "Alice"),
            new(FieldType.Email, "Nom", "alice@example.test"),
            new(FieldType.ShortText, "   ", "blank-label")
        ]);
        if (saved[textKey] != "Alice" || saved[new DraftFieldKey(FieldType.Email, "NOM")] != "alice@example.test" || saved.Count != 2)
            throw new InvalidOperationException("Une clé unique doit être normalisée, isolée par type et ignorer les libellés vides.");

        DraftFieldValueTransferOperations.MergeUniqueValues(saved,
        [
            new(FieldType.ShortText, "Nom", "one"),
            new(FieldType.ShortText, " NOM ", "two")
        ]);
        if (saved.ContainsKey(textKey))
            throw new InvalidOperationException("Une clé source devenue ambiguë doit invalider l'ancienne valeur.");

        var target = DraftFieldValueTransferOperations.GetUniqueTargetKeys(
        [
            new(Guid.NewGuid(), FieldType.ShortText, "Nom"),
            new(Guid.NewGuid(), FieldType.ShortText, " NOM "),
            new(Guid.NewGuid(), FieldType.Email, "Nom"),
            new(Guid.NewGuid(), FieldType.ShortText, "")
        ]);
        if (target.Count != 1 || target.Values.Single() != new DraftFieldKey(FieldType.Email, "NOM"))
            throw new InvalidOperationException("Seules les clés cibles non vides et uniques doivent être réutilisables.");
    }
    private static void AssertDynamicFieldValueValidation()
    {
        var valid = DynamicFieldValueValidationOperations.Validate(
        [
            new(FieldType.Number, "Prix", "12,50"),
            new(FieldType.Email, "Email", "person@example.test"),
            new(FieldType.Url, "Site", "example.test"),
            new(FieldType.Dropdown, "Statut", "Actif", ["Actif", "Inactif"]),
            new(FieldType.ShortText, "Nom", "Alice")
        ]);
        if (valid.Length != 0)
            throw new InvalidOperationException("Les nombres locaux, emails, URL sans schéma et options existantes doivent être acceptés.");

        var invalidCases = new[]
        {
            (new DynamicFieldValidationInput(FieldType.Number, "Prix", "douze"), "doit contenir un nombre valide"),
            (new DynamicFieldValidationInput(FieldType.Email, "Email", "pas-une-adresse"), "email"),
            (new DynamicFieldValidationInput(FieldType.Url, "Site", "javascript:alert(1)"), "URL"),
            (new DynamicFieldValidationInput(FieldType.Dropdown, "Statut", "Archivé", ["Actif"]), "options")
        };
        foreach (var (field, expectedMessage) in invalidCases)
        {
            var error = DynamicFieldValueValidationOperations.Validate([field]);
            if (!error.Contains(expectedMessage, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"La validation du champ {field.FieldType} doit retourner son message d'erreur spécifique.");
        }

        if (DynamicFieldValueValidationOperations.Validate([new(FieldType.Number, "Prix", "   ")]) != string.Empty)
            throw new InvalidOperationException("Une valeur facultative vide ne doit pas déclencher de validation.");
    }

    private static void AssertDraftValueCapture()
    {
        var firstId = Guid.NewGuid();
        var meetingId = Guid.NewGuid();
        var values = DynamicRecordDraftValueOperations.Capture(
        [
            new(firstId, false, "serialized-value"),
            new(meetingId, true, "meeting-payload"),
            new(Guid.NewGuid(), false, string.Empty)
        ]);
        if (values.Count != 2 || values[firstId] != "serialized-value" ||
            values.Values.Any(value => value == "meeting-payload") ||
            !values.Values.Contains(string.Empty))
            throw new InvalidOperationException("La capture du brouillon doit exclure les champs Meetings, conserver les valeurs sérialisées et les valeurs vides.");

        var duplicateId = Guid.NewGuid();
        try
        {
            _ = DynamicRecordDraftValueOperations.Capture(
            [new(duplicateId, false, "one"), new(duplicateId, false, "two")]);
            throw new InvalidOperationException("La capture doit conserver le rejet des identifiants de champ dupliqués.");
        }
        catch (ArgumentException)
        {
            // ToDictionary's existing duplicate-key contract is intentionally preserved.
        }
    }

    private static void AssertDefinitionsArePlacedExactlyOnce()
    {
        var existingBlockId = Guid.NewGuid();
        var missingBlockId = Guid.NewGuid();
        var existingFieldId = Guid.NewGuid();
        var missingFieldId = Guid.NewGuid();
        var otherPageId = Guid.NewGuid();
        IReadOnlyList<DynamicFormTemplatePage> pages =
        [
            new(Guid.NewGuid(), "Général", 0,
            [
                new("Block", existingBlockId, null, 0),
                new("Field", null, existingFieldId, 1)
            ]),
            new(otherPageId, "Autres", 1,
            [
                new("Block", missingBlockId, null, 0)
            ])
        ];

        var completed = DynamicFormPageLayoutOperations.EnsureAllDefinitionsPlaced(
            pages,
            [existingBlockId, missingBlockId, Guid.NewGuid()],
            [existingFieldId, missingFieldId],
            Guid.NewGuid());

        if (completed[0].Items.Count != 4 ||
            completed[0].Items[0].BlockId != existingBlockId ||
            completed[0].Items[1].FieldId != existingFieldId ||
            completed[0].Items[2].BlockId is null ||
            completed[0].Items[2].DisplayOrder != 2 ||
            completed[0].Items[3].FieldId is null ||
            completed[0].Items[3].DisplayOrder != 3 ||
            completed[1].Items.Count != 1 ||
            completed[1].Items[0].BlockId != missingBlockId)
            throw new InvalidOperationException("Les définitions non affectées doivent être ajoutées une seule fois à la première page, sans déplacer les éléments existants.");

        var fallbackPageId = Guid.NewGuid();
        var fallback = DynamicFormPageLayoutOperations.EnsureAllDefinitionsPlaced(
            [],
            [missingBlockId, missingBlockId],
            [missingFieldId, missingFieldId],
            fallbackPageId);
        if (fallback.Count != 1 || fallback[0].Id != fallbackPageId ||
            fallback[0].Title != "Général" ||
            fallback[0].Items.Count != 2 ||
            fallback[0].Items[0].DisplayOrder != 0 ||
            fallback[0].Items[1].DisplayOrder != 1)
            throw new InvalidOperationException("Une disposition vide doit créer une page de repli et dédupliquer les définitions.");

        var unchanged = DynamicFormPageLayoutOperations.EnsureAllDefinitionsPlaced(
            completed,
            [existingBlockId, missingBlockId],
            [existingFieldId, missingFieldId],
            Guid.NewGuid());
        if (unchanged.SelectMany(page => page.Items).Count() != 5)
            throw new InvalidOperationException("L'opération doit être idempotente et ne pas dupliquer les définitions déjà placées.");
    }


    private static void AssertDynamicRecordStructureSnapshotCaptureOperations()
    {
        var blockId = Guid.NewGuid();
        var laterBlockId = Guid.NewGuid();
        var firstFieldId = Guid.NewGuid();
        var secondFieldId = Guid.NewGuid();
        var standaloneId = Guid.NewGuid();
        var plan = DynamicRecordStructureSnapshotCaptureOperations.CreatePlan(
        [
            new(laterBlockId, "Second", 1, [new(secondFieldId, laterBlockId, "B", "Text", 1, null)]),
            new(blockId, "First", 0,
            [
                new(secondFieldId, blockId, "Second field", "Text", 1, """{"b":2}"""),
                new(firstFieldId, blockId, "First field", "Address", 0, null)
            ])
        ],
        [
            new(standaloneId, Guid.Empty, "GPS", "GeoPoint", 2, null),
            new(Guid.NewGuid(), Guid.Empty, "Note", "Text", 0, "[]")
        ]);

        if (plan.Blocks.Count != 2 || plan.Blocks[0].Id != blockId ||
            plan.Blocks[0].Fields[0].Id != firstFieldId ||
            plan.Blocks[0].Fields[1].OptionsJson != """{"b":2}""" ||
            plan.Blocks[1].Id != laterBlockId ||
            plan.StandaloneFields[0].Label != "Note" ||
            plan.StandaloneFields[1].Id != standaloneId)
            throw new InvalidOperationException("La capture de structure doit ordonner les blocs et champs sans perdre les types, options ou identifiants.");
        if (plan.Blocks is not System.Collections.ObjectModel.ReadOnlyCollection<DynamicRecordSnapshotCaptureBlock> ||
            plan.StandaloneFields is not System.Collections.ObjectModel.ReadOnlyCollection<DynamicRecordSnapshotCaptureField> ||
            plan.Blocks[0].Fields is not System.Collections.ObjectModel.ReadOnlyCollection<DynamicRecordSnapshotCaptureField>)
            throw new InvalidOperationException("La structure capturée doit exposer des collections non modifiables.");

        var nullFieldRejected = false;
        try
        {
            DynamicRecordStructureSnapshotCaptureOperations.CreatePlan(
                [new(blockId, "Invalid", 0, new DynamicRecordSnapshotCaptureField[] { null! })],
                []);
        }
        catch (ArgumentException)
        {
            nullFieldRejected = true;
        }

        if (!nullFieldRejected)
            throw new InvalidOperationException("La capture doit rejeter explicitement les champs nuls avant le tri.");

        var firstPageId = Guid.NewGuid();
        var sourceValues = new Dictionary<Guid, string> { [firstFieldId] = "serialized-value" };
        var unlockedIds = new[] { blockId };
        var snapshot = DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData(
            plan, sourceValues, unlockedIds, [firstPageId], Guid.NewGuid());
        sourceValues[firstFieldId] = "mutated-after-capture";
        unlockedIds[0] = laterBlockId;

        if (snapshot.UnlockedBlockIds is HashSet<Guid> ||
            snapshot.Values[firstFieldId] != "serialized-value" ||
            !snapshot.UnlockedBlockIds.Contains(blockId) ||
            snapshot.UnlockedBlockIds.Contains(laterBlockId) ||
            snapshot.SelectedPageId != firstPageId ||
            ReferenceEquals(snapshot.Structure, plan))
            throw new InvalidOperationException("Le snapshot doit détacher les valeurs et verrous de leurs sources et résoudre une page sélectionnée absente.");

        var mutableFields = new List<DynamicRecordSnapshotCaptureField>
        {
            new(firstFieldId, blockId, "Before", "Text", 0, null)
        };
        var mutableBlocks = new List<DynamicRecordSnapshotCaptureBlock>
        {
            new(blockId, "Mutable source", 0, mutableFields)
        };
        var mutablePlan = new DynamicRecordSnapshotCapturePlan(mutableBlocks, []);
        var detached = DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData(
            mutablePlan, new Dictionary<Guid, string>(), [], [firstPageId], firstPageId);
        mutableFields.Add(new(secondFieldId, blockId, "Added later", "Text", 1, null));
        mutableBlocks.Clear();

        if (detached.Structure.Blocks.Count != 1 ||
            detached.Structure.Blocks[0].Fields.Count != 1 ||
            detached.Structure.Blocks[0].Fields[0].Label != "Before" ||
            detached.Structure.Blocks is not System.Collections.ObjectModel.ReadOnlyCollection<DynamicRecordSnapshotCaptureBlock> ||
            detached.Structure.Blocks[0].Fields is not System.Collections.ObjectModel.ReadOnlyCollection<DynamicRecordSnapshotCaptureField>)
            throw new InvalidOperationException("La capture d'un plan fourni par un appelant doit détacher et protéger les collections imbriquées.");

        var alternatingValues = new Dictionary<Guid, string>
        {
            [firstFieldId] = """{"value":"A"}""",
            [standaloneId] = "gps-A"
        };
        var snapshotA = DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData(
            plan, alternatingValues, [blockId], [firstPageId], firstPageId);

        alternatingValues[firstFieldId] = """{"value":"B"}""";
        alternatingValues[standaloneId] = "gps-B";
        alternatingValues[secondFieldId] = "added-in-B";
        var snapshotB = DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData(
            plan, alternatingValues, [laterBlockId], [firstPageId], firstPageId);

        alternatingValues[firstFieldId] = "mutated-after-both-captures";
        if (snapshotA.Values[firstFieldId] != """{"value":"A"}""" ||
            snapshotA.Values[standaloneId] != "gps-A" ||
            snapshotA.Values.ContainsKey(secondFieldId) ||
            snapshotB.Values[firstFieldId] != """{"value":"B"}""" ||
            snapshotB.Values[standaloneId] != "gps-B" ||
            snapshotB.Values[secondFieldId] != "added-in-B")
            throw new InvalidOperationException("Des captures successives doivent conserver des dictionnaires indépendants, y compris les valeurs absentes et les valeurs sérialisées structurées.");

        var snapshotValuesAreReadOnly = false;
        try
        {
            ((IDictionary<Guid, string>)snapshotA.Values)[firstFieldId] = "tampered";
        }
        catch (NotSupportedException)
        {
            snapshotValuesAreReadOnly = true;
        }

        if (!snapshotValuesAreReadOnly ||
            snapshotA.Values[firstFieldId] != """{"value":"A"}""" ||
            snapshotB.Values[firstFieldId] != """{"value":"B"}""")
            throw new InvalidOperationException("Les dictionnaires de snapshots doivent rester non modifiables indépendamment.");

        DynamicRecordSnapshotRestorePlan Restore(DynamicRecordStructureSnapshotData captured) =>
            DynamicRecordStructureSnapshotOperations.CreateRestorePlan(
                captured.Structure.Blocks.Select(block => new DynamicRecordSnapshotBlockDefinition(
                    block.Id,
                    block.Name,
                    block.DisplayOrder,
                    block.Fields.Select(field => new DynamicRecordSnapshotFieldDefinition(field.Id, field.DisplayOrder)).ToArray())),
                captured.Structure.StandaloneFields.Select(field =>
                    new DynamicRecordSnapshotFieldDefinition(field.Id, field.DisplayOrder)),
                captured.Values,
                captured.UnlockedBlockIds,
                [firstPageId],
                captured.SelectedPageId);

        var restoredA = Restore(snapshotA);
        var restoredB = Restore(snapshotB);
        var restoredAAgain = Restore(snapshotA);

        if (restoredA.Blocks[0].Fields.Single(field => field.Id == firstFieldId).SerializedValue != """{"value":"A"}""" ||
            restoredA.StandaloneFields.Single(field => field.Id == standaloneId).SerializedValue != "gps-A" ||
            restoredA.Blocks.Single(block => block.Id == blockId).Fields.Single(field => field.Id == secondFieldId).SerializedValue is not null ||
            !restoredA.Blocks[0].IsUnlocked ||
            restoredB.Blocks[0].Fields.Single(field => field.Id == firstFieldId).SerializedValue != """{"value":"B"}""" ||
            restoredB.StandaloneFields.Single(field => field.Id == standaloneId).SerializedValue != "gps-B" ||
            restoredB.Blocks.Single(block => block.Id == blockId).Fields.Single(field => field.Id == secondFieldId).SerializedValue != "added-in-B" ||
            restoredB.Blocks[0].IsUnlocked ||
            restoredAAgain.Blocks[0].Fields.Single(field => field.Id == firstFieldId).SerializedValue != """{"value":"A"}""" ||
            restoredAAgain.StandaloneFields.Single(field => field.Id == standaloneId).SerializedValue != "gps-A")
            throw new InvalidOperationException("Les restaurations alternées A/B doivent restituer chaque valeur, les champs absents et les verrous sans altérer les snapshots.");
        var snapshotDefinition = new UltimateManager.Models.DynamicForms.FieldDefinition
        {
            Id = firstFieldId,
            BlockDefinitionId = blockId,
            Label = "Avant restauration",
            FieldType = UltimateManager.Models.DynamicForms.FieldType.Dropdown,
            DisplayOrder = 0,
            OptionsJson = """["Entreprise", "Personnel"]"""
        };
        var restoredDefinition = UltimateManager.ViewModels.ClientDynamicRecordViewModel
            .CloneFieldDefinitionForRestore(snapshotDefinition);
        restoredDefinition.Label = "Modifié après restauration";
        restoredDefinition.OptionsJson = """["Interne", "Externe"]""";
        if (snapshotDefinition.Label != "Avant restauration" ||
            snapshotDefinition.OptionsJson != """["Entreprise", "Personnel"]""" ||
            restoredDefinition.Id != snapshotDefinition.Id ||
            restoredDefinition.BlockDefinitionId != snapshotDefinition.BlockDefinitionId ||
            restoredDefinition.FieldType != snapshotDefinition.FieldType ||
            restoredDefinition.DisplayOrder != snapshotDefinition.DisplayOrder)
            throw new InvalidOperationException("La restauration doit cloner les définitions mutables pour qu'une édition ultérieure ne corrompe pas l'historique Undo/Redo.");
    }

    private static void AssertDynamicFieldOptionsCopyOperations()
    {
        if (!DynamicFieldOptionsCopyOperations.TryCreateCopyText("""["Entreprise", "Personnel"]""", out var copied) ||
            copied != "Entreprise; Personnel")
            throw new InvalidOperationException("Les options Dropdown valides doivent être converties en texte indépendant pour la copie.");

        foreach (var invalid in new string?[]
        {
            null,
            "",
            "  ",
            "null",
            "[]",
            """["Unique"]""",
            """["Entreprise", null]""",
            """["Entreprise", "   "]""",
            """["Entreprise", " entreprise "]""",
            """["Entreprise; partenaire", "Personnel"]""",
            """["Entreprise", "Personnel\nAutre"]""",
            "{invalid}"
        })
        {
            if (DynamicFieldOptionsCopyOperations.TryCreateCopyText(invalid, out var ignored) || ignored.Length != 0)
                throw new InvalidOperationException("Une liste Dropdown absente, invalide ou normalisée à moins de deux options ne doit pas remplacer les options de destination.");
        }

        if (!DynamicFieldOptionsCopyOperations.TryCreateCopyText(
                """[" Entreprise ", null, "Personnel", " entreprise ", "  "]""",
                out var normalized) ||
            normalized != "Entreprise; Personnel")
            throw new InvalidOperationException("La copie Dropdown doit appliquer la même normalisation que la mise à jour des options sans partager les données sources.");
    }

    private static void AssertStructureSnapshotPageSelection()
    {
        var firstPageId = Guid.NewGuid();
        var selectedPageId = Guid.NewGuid();
        var pages = new[] { firstPageId, selectedPageId };

        if (DynamicRecordStructureSnapshotOperations.ResolveSelectedPageId(pages, selectedPageId) != selectedPageId)
            throw new InvalidOperationException("La restauration doit conserver la page sélectionnée lorsqu'elle existe encore.");

        if (DynamicRecordStructureSnapshotOperations.ResolveSelectedPageId(pages, Guid.NewGuid()) != firstPageId)
            throw new InvalidOperationException("La restauration doit revenir à la première page lorsque la page mémorisée n'existe plus.");

        if (DynamicRecordStructureSnapshotOperations.ResolveSelectedPageId([], selectedPageId) != Guid.Empty)
            throw new InvalidOperationException("La restauration doit utiliser Guid.Empty lorsqu'aucune page n'existe.");

        var blockId = Guid.NewGuid();
        var firstFieldId = Guid.NewGuid();
        var secondFieldId = Guid.NewGuid();
        var standaloneId = Guid.NewGuid();
        var valuesById = new Dictionary<Guid, string>
        {
            [firstFieldId] = "first-value",
            [secondFieldId] = "second-value",
            [standaloneId] = "standalone-value"
        };
        var unlocked = new HashSet<Guid> { blockId };
        var plan = DynamicRecordStructureSnapshotOperations.CreateRestorePlan(
        [
            new(blockId, "Bloc", 2,
            [
                new(secondFieldId, 20),
                new(firstFieldId, 10)
            ])
        ],
        [
            new(standaloneId, 5)
        ],
        valuesById,
        unlocked,
        pages,
        selectedPageId);

        if (plan.Blocks.Count != 1 || plan.Blocks[0].Id != blockId ||
            plan.Blocks[0].Fields[0].Id != firstFieldId ||
            plan.Blocks[0].Fields[0].SerializedValue != "first-value" ||
            plan.Blocks[0].Fields[1].SerializedValue != "second-value" ||
            !plan.Blocks[0].IsUnlocked ||
            plan.StandaloneFields.Count != 1 ||
            plan.StandaloneFields[0].Id != standaloneId ||
            plan.StandaloneFields[0].SerializedValue != "standalone-value" ||
            plan.SelectedPageId != selectedPageId)
            throw new InvalidOperationException("Le plan de restauration doit ordonner les blocs et champs, restituer leurs valeurs et préserver les verrous et la page sélectionnée.");

        var missingValuePlan = DynamicRecordStructureSnapshotOperations.CreateRestorePlan(
            [new(blockId, "Bloc", 0, [new(firstFieldId, 0)])],
            [],
            new Dictionary<Guid, string>(),
            new HashSet<Guid>(),
            pages,
            Guid.NewGuid());
        if (missingValuePlan.Blocks[0].Fields[0].SerializedValue is not null ||
            missingValuePlan.SelectedPageId != firstPageId)
            throw new InvalidOperationException("Une valeur absente doit rester absente et une page inconnue doit retomber sur la première page.");
    }

    private static void AssertBoundedUndoRedoHistory()
    {
        var history = new BoundedUndoRedoHistory<int>(capacity: 2);
        history.Push(1);
        history.Push(2);
        history.Push(3);
        if (!history.CanUndo || history.CanRedo)
            throw new InvalidOperationException("Push doit activer Undo et effacer Redo.");

        if (!history.TryUndo(4, out var previous) || previous != 3 ||
            !history.TryUndo(3, out previous) || previous != 2 ||
            history.TryUndo(2, out _))
            throw new InvalidOperationException("La capacité doit conserver les deux états Undo les plus récents.");

        if (!history.TryRedo(3, out var next) || next != 3 ||
            !history.TryRedo(2, out next) || next != 4 ||
            history.TryRedo(3, out _))
            throw new InvalidOperationException("Redo doit restaurer les états dans l'ordre attendu.");

        history.Push(10);
        if (!history.TryUndo(11, out previous) || previous != 10)
            throw new InvalidOperationException("Le nouvel état doit être annulable.");
        history.Push(20);
        if (history.CanRedo)
            throw new InvalidOperationException("Une nouvelle modification après Undo doit invalider Redo.");

        history.Clear();
        if (history.CanUndo || history.CanRedo ||
            history.TryUndo(0, out _) || history.TryRedo(0, out _))
            throw new InvalidOperationException("Clear doit vider les deux historiques.");

    }

    private static string[] FindSourceViolations(
        string root,
        IEnumerable<string> paths,
        IReadOnlyCollection<string> forbiddenTokens) =>
        paths.SelectMany(path => File.ReadLines(path)
            .Select((line, index) => new { Path = path, Line = index + 1, Text = line.Trim() })
            .Where(item => !item.Text.StartsWith("//", StringComparison.Ordinal) &&
                           forbiddenTokens.Any(token => item.Text.Contains(token, StringComparison.Ordinal)))
            .Select(item => $"{Path.GetRelativePath(root, item.Path)}:{item.Line}: {item.Text}"))
            .ToArray();

    private static void AssertProjectHasNoForbiddenPackages(
        string projectPath,
        string layer,
        IReadOnlyCollection<string> allowedProjectReferenceSuffixes)
    {
        if (!File.Exists(projectPath))
            throw new FileNotFoundException($"Le projet {layer} est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var packageIds = document.Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();

        var forbidden = packageIds.Where(id =>
            id.StartsWith("sqlite", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("Microsoft.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Maui", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (forbidden.Length > 0)
            throw new InvalidOperationException(
                $"{layer} references forbidden packages: {string.Join(", ", forbidden)}.");

        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();
        var unexpectedReferences = projectReferences
            .Where(reference => !allowedProjectReferenceSuffixes.Any(allowed =>
                reference.Replace('\\', '/').EndsWith(allowed, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (unexpectedReferences.Length > 0 || projectReferences.Length != allowedProjectReferenceSuffixes.Count)
            throw new InvalidOperationException(
                $"{layer} has an invalid project dependency graph: {string.Join(", ", projectReferences)}.");
    }



    private static void AssertMauiCompositionBoundary(string root)
    {
        var projectPath = Path.Combine(root, "UltimateManager.csproj");
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("Le projet hôte MAUI est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => Path.GetFileName(((string?)element.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var expectedReferences = new[]
        {
            "UltimateManager.Application.csproj",
            "UltimateManager.Domain.csproj",
            "UltimateManager.Infrastructure.csproj"
        }.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        if (!projectReferences.SequenceEqual(expectedReferences, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"The MAUI composition root must reference only Domain, Application and Infrastructure. Found: {string.Join(", ", projectReferences)}.");
    }

    private static void AssertStaticServiceLocatorIsAbsent(string root)
    {
        var sourceFiles = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                           !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                           !path.Contains($"{Path.DirectorySeparatorChar}Tests{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
        var usages = FindSourceViolations(root, sourceFiles, ["App.Services"]);
        if (usages.Length > 0)
            throw new InvalidOperationException(
                "The application service locator must not be reintroduced:" +
                Environment.NewLine + string.Join(Environment.NewLine, usages));
    }

    private static void AssertShellRoutesAreRegisteredInDependencyInjection(string root)
    {
        var shellPath = Path.Combine(root, "AppShell.xaml.cs");
        var compositionPath = Path.Combine(root, "MauiProgram.cs");
        if (!File.Exists(shellPath) || !File.Exists(compositionPath))
            throw new FileNotFoundException("Shell or MAUI composition root is missing.");

        var shell = File.ReadAllText(shellPath);
        var composition = File.ReadAllText(compositionPath);
        var routeMatches = Regex.Matches(
                shell,
                @"Routing\.RegisterRoute\(nameof\((?<type>\w+)\),\s*typeof\(\k<type>\)\)")
            .Select(match => match.Groups["type"].Value)
            .ToArray();

        if (routeMatches.Length == 0)
            throw new InvalidOperationException("No typed Shell routes were found to validate.");

        var duplicateRoutes = routeMatches
            .GroupBy(type => type, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        if (duplicateRoutes.Length > 0)
            throw new InvalidOperationException(
                "Shell route names must be registered exactly once: " + string.Join(", ", duplicateRoutes));

        // Root tabs are activated lazily by DataTemplate, not by Routing.RegisterRoute.
        // Keep their DI registration covered by the same composition boundary test.
        var expectedRootPages = new[] { "ClientsPage", "AgendaPage" };
        var rootPageMatches = Regex.Matches(
                shell,
                @"new DataTemplate\(\(\)\s*=>\s*services\.GetRequiredService<(?<type>\w+)>\(\)\)")
            .Select(match => match.Groups["type"].Value)
            .ToArray();
        if (!rootPageMatches.OrderBy(type => type, StringComparer.Ordinal)
                .SequenceEqual(expectedRootPages.OrderBy(type => type, StringComparer.Ordinal), StringComparer.Ordinal))
            throw new InvalidOperationException(
                "Shell root DataTemplates must resolve exactly ClientsPage and AgendaPage through DI. Found: " +
                string.Join(", ", rootPageMatches));

        var allShellPages = routeMatches.Concat(expectedRootPages)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var missingTransientRegistrations = allShellPages.Where(type =>
            !Regex.IsMatch(
                composition,
                $@"builder\.Services\.AddTransient\s*<\s*{Regex.Escape(type)}\s*>\s*\("))
            .ToArray();

        if (missingTransientRegistrations.Length > 0)
            throw new InvalidOperationException(
                "Every Shell route and root page must be registered as transient in the MAUI DI container: " +
                string.Join(", ", missingTransientRegistrations));
    }

    private static void AssertInfrastructureProjectBoundary(string root)
    {
        var projectPath = Path.Combine(root, "src", "UltimateManager.Infrastructure", "UltimateManager.Infrastructure.csproj");
        if (!File.Exists(projectPath))
            throw new FileNotFoundException("Le projet Infrastructure est introuvable.", projectPath);

        var document = XDocument.Load(projectPath);
        var projectReferences = document.Descendants("ProjectReference")
            .Select(element => Path.GetFileName(((string?)element.Attribute("Include") ?? string.Empty).Replace('\\', '/')))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var expectedReferences = new[]
        {
            "UltimateManager.Application.csproj",
            "UltimateManager.Domain.csproj"
        }.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();

        if (!projectReferences.SequenceEqual(expectedReferences, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Infrastructure must reference only Application and Domain. Found: {string.Join(", ", projectReferences)}.");

        var packageIds = document.Descendants("PackageReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();
        var forbiddenPackages = packageIds.Where(id =>
            id.StartsWith("Microsoft.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Maui", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("CommunityToolkit.Mvvm", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (forbiddenPackages.Length > 0)
            throw new InvalidOperationException(
                $"Infrastructure references presentation packages: {string.Join(", ", forbiddenPackages)}.");
    }

    private static IEnumerable<string> EnumerateSourceFiles(string directory) =>
        Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) &&
                           !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));

    private static string FindRepositoryRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(start);
            while (current is not null)
            {
                if (Directory.Exists(Path.Combine(current.FullName, "src", "UltimateManager.Domain")) &&
                    Directory.Exists(Path.Combine(current.FullName, "src", "UltimateManager.Application")))
                    return current.FullName;

                current = current.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "Impossible de localiser la racine du dépôt pour le test de frontières architecturales.");
    }
}