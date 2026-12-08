namespace UltimateManager.Application.Locations;

/// <summary>Result of a user-selected geographic location.</summary>
public sealed record LocationResult(
    double Latitude,
    double Longitude,
    string Address,
    string? PlaceId = null);
