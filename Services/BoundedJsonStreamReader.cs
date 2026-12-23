namespace UltimateManager.Services;

/// <summary>
/// Reads JSON from an untrusted stream while enforcing a strict byte budget
/// before allocating the deserialized object graph.
/// </summary>
internal static class BoundedJsonStreamReader
{
    public static async Task<T?> DeserializeAsync<T>(
        Stream source,
        System.Text.Json.JsonSerializerOptions options,
        long maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        if (!source.CanRead)
            throw new ArgumentException("Le flux source doit être lisible.", nameof(source));
        if (maximumBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));

        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalBytes = 0;
        while (true)
        {
            var read = await source.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken);
            if (read == 0)
                break;

            totalBytes = checked(totalBytes + read);
            if (totalBytes > maximumBytes)
                throw new InvalidDataException("Le fichier de sauvegarde dépasse la taille maximale autorisée.");

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        buffer.Position = 0;
        return await System.Text.Json.JsonSerializer.DeserializeAsync<T>(
            buffer, options, cancellationToken);
    }

    public static IReadOnlyList<T> ValidateRecords<T>(
        IReadOnlyList<T?>? items,
        Func<T, Guid> idSelector)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(idSelector);
        if (items is null)
            return [];

        var records = new List<T>(items.Count);
        var ids = new HashSet<Guid>();
        foreach (var item in items)
        {
            if (item is null)
                throw new InvalidDataException("La sauvegarde contient une entrée de contact nulle ou invalide.");

            var id = idSelector(item);
            if (id != Guid.Empty && !ids.Add(id))
                throw new InvalidDataException("La sauvegarde contient plusieurs contacts avec le même identifiant.");

            records.Add(item);
        }

        return records;
    }
}
