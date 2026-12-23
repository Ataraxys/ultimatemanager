using System.Net.Http.Json;
using System.Text.Json;

namespace UltimateManager.Services;

public sealed class GooglePlaceSearchProvider : IPlaceSearchProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public GooglePlaceSearchProvider(HttpClient httpClient)
        : this(httpClient, GoogleApiConfiguration.ApiKey)
    {
    }

    public GooglePlaceSearchProvider(HttpClient httpClient, string apiKey)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _apiKey = apiKey ?? string.Empty;
    }

    public async Task<IReadOnlyList<PlaceSuggestion>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }
        EnsureApiKeyConfigured();

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:autocomplete")
        {
            Content = JsonContent.Create(new { input = query.Trim() }, options: JsonOptions)
        };
        request.Headers.Add("X-Goog-Api-Key", _apiKey);
        request.Headers.Add("X-Goog-FieldMask", "suggestions.placePrediction.placeId,suggestions.placePrediction.text.text");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "Places autocomplete", cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
        if (!document.RootElement.TryGetProperty("suggestions", out var suggestions))
        {
            return [];
        }

        return suggestions.EnumerateArray()
            .Select(suggestion => suggestion.TryGetProperty("placePrediction", out var prediction) ? prediction : default)
            .Where(prediction => prediction.ValueKind != JsonValueKind.Undefined &&
                                 prediction.TryGetProperty("placeId", out _) &&
                                 prediction.TryGetProperty("text", out _))
            .Select(prediction => new PlaceSuggestion(
                prediction.GetProperty("placeId").GetString() ?? string.Empty,
                prediction.GetProperty("text").GetProperty("text").GetString() ?? string.Empty))
            .Where(suggestion => !string.IsNullOrWhiteSpace(suggestion.PlaceId) && !string.IsNullOrWhiteSpace(suggestion.Description))
            .ToArray();
    }

    public async Task<LocationResult?> GetLocationAsync(
        string placeId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(placeId))
        {
            return null;
        }
        EnsureApiKeyConfigured();

        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://places.googleapis.com/v1/places/{Uri.EscapeDataString(placeId)}");
        request.Headers.Add("X-Goog-Api-Key", _apiKey);
        request.Headers.Add("X-Goog-FieldMask", "id,formattedAddress,location");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, "Place details", cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
        var root = document.RootElement;
        if (!root.TryGetProperty("location", out var location) ||
            !location.TryGetProperty("latitude", out var latitude) ||
            !location.TryGetProperty("longitude", out var longitude))
        {
            return null;
        }

        var latitudeValue = latitude.GetDouble();
        var longitudeValue = longitude.GetDouble();
        if (!IsValidCoordinates(latitudeValue, longitudeValue))
            throw new InvalidDataException("Google Places a renvoyé des coordonnées géographiques invalides.");

        return new LocationResult(
            latitudeValue,
            longitudeValue,
            root.TryGetProperty("formattedAddress", out var address) ? NormalizeAddress(address.GetString()) : string.Empty,
            root.TryGetProperty("id", out var id) ? id.GetString() : placeId);
    }

    public async Task<string?> ResolveAddressAsync(
        double latitude,
        double longitude,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidCoordinates(latitude, longitude))
            throw new ArgumentOutOfRangeException(nameof(latitude), "Les coordonnées doivent être finies et comprises dans les limites géographiques.");

        EnsureApiKeyConfigured();

        var url = $"https://maps.googleapis.com/maps/api/geocode/json?latlng={latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}&key={Uri.EscapeDataString(_apiKey)}";
        using var response = await _httpClient.GetAsync(url, cancellationToken);
        await EnsureSuccessAsync(response, "Reverse geocoding", cancellationToken);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
        var root = document.RootElement;
        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;
        if (string.Equals(status, "ZERO_RESULTS", StringComparison.Ordinal))
        {
            return null;
        }
        if (!string.Equals(status, "OK", StringComparison.Ordinal))
        {
            throw new GooglePlacesApiException("Reverse geocoding", response.StatusCode, status);
        }

        return root.TryGetProperty("results", out var results) && results.GetArrayLength() > 0 &&
               results[0].TryGetProperty("formatted_address", out var address)
            ? NormalizeAddress(address.GetString())
            : null;
    }

    private static bool IsValidCoordinates(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;

    private void EnsureApiKeyConfigured()
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            throw new InvalidOperationException("La clé Google Maps n'est pas configurée pour cette installation.");
        }
    }

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string operation,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        string? serviceStatus = null;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var error = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (error.RootElement.TryGetProperty("error", out var errorElement) &&
                errorElement.ValueKind == JsonValueKind.Object &&
                errorElement.TryGetProperty("status", out var statusElement) &&
                statusElement.ValueKind == JsonValueKind.String)
                serviceStatus = statusElement.GetString();
        }
        catch (JsonException)
        {
            // HTTP status remains authoritative when an upstream proxy returns non-JSON.
        }

        throw new GooglePlacesApiException(operation, response.StatusCode, serviceStatus);
    }

    private static string NormalizeAddress(string? address)
    {
        return string.IsNullOrWhiteSpace(address)
            ? string.Empty
            : string.Join(", ", address.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
