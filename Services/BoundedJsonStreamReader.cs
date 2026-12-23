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

    public static IReadOnlyList<T> RejectNullItems<T>(IReadOnlyList<T?>? items)
        where T : class
    {
        if (items is null)
            return [];

        if (items.Any(item => item is null))
            throw new InvalidDataException("La sauvegarde contient une entrée de contact nulle ou invalide.");

        return items.Select(item => item!).ToArray();
    }
}
