using System.IO.Compression;
using System.Text.Json;

namespace UltimateManager.Services;

/// <summary>
/// Validates the complete archive contract before a generated backup replaces the last known-good file.
/// This is a pre-publication integrity check, not a restore/import implementation.
/// </summary>
internal static class BackupArchiveValidator
{
    private const int SupportedFormatVersion = 2;
    private static readonly string[] RequiredEntries =
    [
        "manifest.json", "workspace.json", "meetings.json", "clients.json",
        "templates.json", "blocks.json", "block-templates.json",
        "block-template-fields.json", "fields.json", "records.json",
        "record-blocks.json", "values.json"
    ];

    public static void Validate(ZipArchive archive, Guid expectedWorkspaceId)
    {
        ArgumentNullException.ThrowIfNull(archive);
        if (expectedWorkspaceId == Guid.Empty)
            throw new ArgumentException("L’identifiant de l’espace de travail est obligatoire.", nameof(expectedWorkspaceId));

        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            ValidateEntryName(entry.FullName);
            if (!entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException($"L’archive contient une entrée dupliquée : {entry.FullName}.");
        }

        foreach (var required in RequiredEntries)
        {
            if (!entries.ContainsKey(required))
                throw new InvalidDataException($"L’archive est incomplète : entrée {required} absente.");
        }

        using var manifest = Parse(entries["manifest.json"]);
        var root = manifest.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("formatVersion", out var version) ||
            !version.TryGetInt32(out var formatVersion) ||
            formatVersion != SupportedFormatVersion)
            throw new InvalidDataException("La version du format de sauvegarde est absente ou non prise en charge.");

        if (!root.TryGetProperty("workspaceId", out var workspaceIdElement) ||
            !workspaceIdElement.TryGetGuid(out var workspaceId) ||
            workspaceId != expectedWorkspaceId)
            throw new InvalidDataException("L’espace de travail du manifeste ne correspond pas à la sauvegarde capturée.");

        using var workspace = Parse(entries["workspace.json"]);
        if (workspace.RootElement.ValueKind != JsonValueKind.Object ||
            !workspace.RootElement.TryGetProperty("id", out var workspaceIdProperty) ||
            !workspaceIdProperty.TryGetGuid(out var payloadWorkspaceId) ||
            payloadWorkspaceId != expectedWorkspaceId)
            throw new InvalidDataException("La section workspace.json ne correspond pas au manifeste.");

        foreach (var name in RequiredEntries)
        {
            if (name is "manifest.json" or "workspace.json")
                continue;
            using var document = Parse(entries[name]);
        }

        ValidateDocumentAttachments(entries["values.json"], entries);
    }

    private static JsonDocument Parse(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"La section {entry.FullName} contient un JSON invalide.", exception);
        }
    }

    private static void ValidateDocumentAttachments(
        ZipArchiveEntry valuesEntry,
        IReadOnlyDictionary<string, ZipArchiveEntry> entries)
    {
        using var values = Parse(valuesEntry);
        if (values.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("La section values.json doit être un tableau.");

        foreach (var value in values.RootElement.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.Object ||
                !value.TryGetProperty("valueJson", out var valueJson) ||
                valueJson.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Une valeur de champ de l’archive est mal formée.");

            var serializedValue = valueJson.GetString();
            if (string.IsNullOrWhiteSpace(serializedValue))
                continue;

            JsonDocument payloadDocument;
            try
            {
                payloadDocument = JsonDocument.Parse(serializedValue);
            }
            catch (JsonException)
            {
                // Older non-document field values may contain legacy, non-JSON text.
                // Document fields are validated by CompleteBackupService while exporting.
                continue;
            }

            using var payload = payloadDocument;
            if (payload.RootElement.ValueKind != JsonValueKind.Object ||
                !payload.RootElement.TryGetProperty("filePath", out var filePath) ||
                filePath.ValueKind != JsonValueKind.String)
                continue;

            var path = filePath.GetString();
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("attachments/", StringComparison.Ordinal))
                throw new InvalidDataException("Une pièce jointe référence un chemin d’archive invalide.");
            ValidateEntryName(path);
            if (!entries.ContainsKey(path))
                throw new InvalidDataException($"La pièce jointe référencée est absente de l’archive : {path}.");
        }
    }

    private static void ValidateEntryName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith("/", StringComparison.Ordinal) ||
            name.Contains('\\') || name.Contains(':'))
            throw new InvalidDataException($"Nom d’entrée ZIP invalide : {name}.");

        var segments = name.Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."))
            throw new InvalidDataException($"Chemin d’entrée ZIP non sûr : {name}.");
    }
}
