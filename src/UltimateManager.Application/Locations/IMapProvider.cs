namespace UltimateManager.Application.Locations;

/// <summary>
/// Application port for selecting a location. The host supplies the platform
/// adapter; application and presentation code do not depend on a map vendor.
/// </summary>
public interface IMapProvider
{
    Task<LocationResult?> PickAsync(
        LocationResult? initialLocation = null,
        CancellationToken cancellationToken = default);
}
